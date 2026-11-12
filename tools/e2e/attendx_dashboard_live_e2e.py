import os
import re
import subprocess
import sys
import tempfile
import time
import urllib.request
from datetime import datetime, timedelta, timezone
from pathlib import Path

from playwright.sync_api import expect, sync_playwright

REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "ASI.Basecode.WebApp" / "ASI.Basecode.WebApp.csproj"
BASE = os.environ.get("BASE_URL", "http://127.0.0.1:5199").rstrip("/")
SQL_SERVER = os.environ.get("SQL_SERVER", r"(localdb)\AttendXLocalDB")
SQL_DB = os.environ.get("SQL_DB", "attendx_db")
SLOW_MO = int(os.environ.get("SLOW_MO", "500"))
HEADLESS = os.environ.get("HEADLESS", "0") == "1"
START_APP = os.environ.get("START_APP", "1") == "1"
KEEP_FIXTURES = os.environ.get("KEEP_FIXTURES", "0") == "1"
ART = Path(tempfile.gettempdir()) / "attendx-dashboard-e2e"
ART.mkdir(parents=True, exist_ok=True)
TITLE_PREFIX = "E2E Dashboard Event"
TEMP_USER = "E2E-DASH-CANCEL"
HASH = "cfbzqSaSYr14cybYqE08uw=="


def sql(query):
    result = subprocess.run(
        ["sqlcmd", "-S", SQL_SERVER, "-d", SQL_DB, "-h", "-1", "-W", "-b", "-Q", f"SET NOCOUNT ON; {query}"],
        capture_output=True, text=True, timeout=60)
    if result.returncode != 0:
        raise RuntimeError(result.stdout + "\n" + result.stderr)
    return result.stdout.strip()


def scalar(query):
    lines = [line.strip() for line in sql(query).splitlines() if line.strip()]
    return lines[-1]


def health():
    try:
        with urllib.request.urlopen(BASE + "/Account/Login", timeout=2) as r:
            return r.status == 200
    except Exception:
        return False


def cleanup():
    sql(f"""
DECLARE @eid int = (SELECT TOP 1 id FROM events WHERE title LIKE '{TITLE_PREFIX}%' ORDER BY id DESC);
IF @eid IS NOT NULL
BEGIN
    DELETE l FROM attendance_modification_logs l
        JOIN attendances a ON a.id = l.attendance_id
        JOIN event_registrations r ON r.id = a.registration_id
        WHERE r.event_id = @eid;
    DELETE FROM activity_logs WHERE details LIKE '%{TITLE_PREFIX}%';
    DELETE FROM notifications WHERE event_id = @eid;
    DELETE a FROM attendances a JOIN event_registrations r ON r.id = a.registration_id WHERE r.event_id = @eid;
    DELETE FROM event_registrations WHERE event_id = @eid;
    DELETE FROM events WHERE id = @eid;
END
DECLARE @uid int = (SELECT id FROM users WHERE student_number = '{TEMP_USER}');
IF @uid IS NOT NULL
BEGIN
    DELETE FROM activity_logs WHERE created_by = @uid;
    DELETE FROM users WHERE id = @uid;
END
""")


def setup():
    now = datetime.now(timezone.utc).replace(tzinfo=None) + timedelta(hours=8)
    start = (now - timedelta(minutes=30)).strftime("%Y-%m-%d %H:%M:%S")
    end = (now + timedelta(hours=2)).strftime("%Y-%m-%d %H:%M:%S")
    deadline = (now - timedelta(days=1)).strftime("%Y-%m-%d %H:%M:%S")
    title = f"{TITLE_PREFIX} {now.strftime('%Y%m%d-%H%M%S')}"
    cleanup()
    eid = int(scalar(f"""
INSERT INTO events (organization_id,title,description,venue,start_time,end_time,registration_deadline,capacity,allow_waitlist,status,created_time,updated_time)
VALUES (4,N'{title}',N'Dashboard live verification',N'Dashboard Hall',CONVERT(datetime2,'{start}'),CONVERT(datetime2,'{end}'),CONVERT(datetime2,'{deadline}'),10,1,N'Ongoing',SYSDATETIME(),SYSDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS int);
"""))
    uid = int(scalar(f"""
INSERT INTO users (user_id,student_number,first_name,last_name,email,password_hash,status,created_time,updated_time)
VALUES (N'Student',N'{TEMP_USER}',N'Cara',N'Cancelled',N'e2e.dash.cancel@attendx.test',N'{HASH}',N'Active',SYSDATETIME(),SYSDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS int);
"""))
    sql(f"""
INSERT INTO event_registrations (event_id,student_id,individual_qr_code,status,created_by,created_time,updated_by,updated_time) VALUES
({eid},5,N'AXP-{eid}-5-DAB000000001',N'Registered',5,SYSDATETIME(),5,SYSDATETIME()),
({eid},2,N'AXP-{eid}-2-DAB000000002',N'Confirmed',2,SYSDATETIME(),2,SYSDATETIME()),
({eid},3,N'AXP-{eid}-3-DAB000000003',N'Registered',3,SYSDATETIME(),3,SYSDATETIME()),
({eid},4,N'AXP-{eid}-4-DAB000000004',N'Registered',4,SYSDATETIME(),4,SYSDATETIME()),
({eid},7,N'AXP-{eid}-7-DAB000000005',N'Registered',7,SYSDATETIME(),7,SYSDATETIME()),
({eid},8,N'AXP-{eid}-8-DAB000000006',N'Waitlisted',8,SYSDATETIME(),8,SYSDATETIME()),
({eid},{uid},N'AXP-{eid}-{uid}-DAB000000007',N'Cancelled',{uid},SYSDATETIME(),{uid},SYSDATETIME());
""")
    # Attendance statuses for four confirmed students; student 7 has none (not checked in).
    def add_attendance(student_id, minutes_ago, method, status):
        sql(f"""
INSERT INTO attendances (registration_id,event_id,student_id,check_in_time,attendance_method,status,notes,created_by,created_time,updated_by,updated_time)
SELECT r.id,{eid},r.student_id,DATEADD(minute,-{minutes_ago},SYSDATETIME()),N'{method}',N'{status}',NULL,NULL,SYSDATETIME(),NULL,SYSDATETIME()
FROM event_registrations r
WHERE r.event_id={eid} AND r.student_id={student_id};
""")

    add_attendance(5, 10, "Individual_QR", "Present")
    add_attendance(2, 5, "Individual_QR", "Late")
    add_attendance(3, 8, "Manual", "Excused")
    add_attendance(4, 7, "Manual", "Absent")
    return eid, title, now


def main():
    app = None
    log = None
    try:
        if not health():
            if not START_APP:
                raise RuntimeError(f"No app is listening at {BASE} and START_APP=0.")
            env = os.environ.copy()
            env["ASPNETCORE_URLS"] = BASE
            log = open(ART / "app.log", "w", encoding="utf-8")
            app = subprocess.Popen(["dotnet", "run", "--project", str(PROJECT),
                                    "--no-build", "--no-launch-profile"],
                                   cwd=str(REPO), env=env, stdout=log, stderr=subprocess.STDOUT,
                                   creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if os.name == "nt" else 0)
            for _ in range(70):
                if health():
                    break
                time.sleep(1)
            if not health():
                raise RuntimeError("App did not start")
        eid, title, _ = setup()
        print(f"Temporary dashboard event: {eid} ({title})")
        with sync_playwright() as p:
            browser = p.chromium.launch(channel="chrome", headless=HEADLESS, slow_mo=SLOW_MO, args=["--start-maximized"])
            page = browser.new_page(no_viewport=True)
            page.set_default_timeout(20000)
            page.goto(BASE + "/Account/Login")
            page.fill("#UserId", "ORG-BSCS-1004")
            page.fill("#Password", "Al-4223680!")
            page.click("#loginForm button[type=submit]")
            page.wait_for_url(lambda url: "/Account/Login" not in url)
            page.goto(BASE + f"/Organizer/EventDashboard?id={eid}", wait_until="domcontentloaded")

            reg = page.locator("section.sx-card").filter(has_text="Registration summary").first
            att = page.locator("section.sx-card").filter(has_text="Attendance summary").first
            recent = page.locator("section.sx-card").filter(has_text="Recent check-ins").first
            shortcuts = page.locator("section.sx-card").filter(has_text="Event management shortcuts").first

            reg_text = reg.inner_text()
            att_text = att.inner_text()
            recent_text = recent.inner_text()
            short_text = shortcuts.inner_text()

            print("Registration summary:\n" + reg_text)
            print("Attendance summary:\n" + att_text)
            print("Recent check-ins:\n" + recent_text)
            print("Shortcuts:\n" + short_text)

            checks = []
            def check(ok, msg):
                print(("PASS: " if ok else "FAIL: ") + msg)
                checks.append(ok)
                if not ok:
                    raise AssertionError(msg)

            check(re.search(r"Confirmed\s+5", reg_text) is not None, "Confirmed count is 5")
            check(re.search(r"Waitlisted\s+1", reg_text) is not None, "Waitlisted count is 1")
            check(re.search(r"Cancelled\s+1", reg_text) is not None, "Cancelled count is 1")
            check(re.search(r"Seats remaining\s+5", reg_text) is not None, "Seats remaining is 5")
            check(re.search(r"Capacity utilization\s+50%", reg_text) is not None, "Capacity utilization is 50%")
            check("5 of 10 seats filled" in reg_text, "Capacity sentence is correct")

            check(re.search(r"40%", att_text) is not None, "Check-in rate is 40%")
            check("2 of 5 confirmed registrations checked in" in att_text, "Checked-in count is 2 of 5")
            check(re.search(r"Present\s+1", att_text) is not None, "Present count is 1")
            check(re.search(r"Late\s+1", att_text) is not None, "Late count is 1")
            check(re.search(r"Excused\s+1", att_text) is not None, "Excused count is 1")
            check(re.search(r"Absent\s+1", att_text) is not None, "Explicit Absent is shown while ongoing")
            check(re.search(r"Not checked in\s+1", att_text) is not None, "Not checked in count is 1")

            check("Anton Cruz" in recent_text and "Antonio Lentejas" in recent_text, "Recent check-ins show the two arrivals")
            check(recent_text.index("Anton Cruz") < recent_text.index("Antonio Lentejas"), "Recent check-ins are newest first")
            check("Shawn Levi Godinez" not in recent_text and "Dennis Cabahug" not in recent_text, "Excused/Absent are not recent arrivals")
            check("Xian Lines" not in recent_text, "Unrecorded students are not check-ins")

            check(short_text.count("Scan student pass") == 1, "Shortcut: Scan student pass")
            check(short_text.count("Participant management") == 1, "Shortcut: Participant management")
            check(short_text.count("Register walk-in") == 1, "Shortcut: Register walk-in")
            check(short_text.count("Event reports") == 1, "Shortcut: Event reports")
            check(short_text.count("Manage event") == 1, "Shortcut: Manage event")
            check(short_text.count("Edit event details") == 1, "Shortcut: Edit event details")
            check(shortcuts.locator(".ox-shortcut.is-disabled").count() == 0, "All shortcuts enabled for an ongoing event")

            page.screenshot(path=str(ART / "01_dashboard_ongoing.png"), full_page=True)

            # Finalize the event and verify the summary/shortcuts update.
            sql(f"UPDATE events SET status=N'Completed' WHERE id={eid};")
            page.reload(wait_until="domcontentloaded")
            att_text2 = page.locator("section.sx-card").filter(has_text="Attendance summary").first.inner_text()
            short_text2 = page.locator("section.sx-card").filter(has_text="Event management shortcuts").first.inner_text()
            check("Completed" in page.locator("body").inner_text(), "Header shows effective Completed status")
            check(re.search(r"Absent\s+2", att_text2) is not None, "Finalized event counts unrecorded as Absent (2 total)")
            check("Not checked in" not in att_text2, "Finalized event hides Not checked in")
            check(page.locator("section.sx-card").filter(has_text="Event management shortcuts").first.locator(".ox-shortcut.is-disabled").count() == 3,
                  "Completed event disables scan, walk-in, and edit shortcuts")
            check("This event has ended" in short_text2, "Disabled shortcuts explain that the event ended")
            page.screenshot(path=str(ART / "02_dashboard_completed.png"), full_page=True)

            browser.close()
            print(f"RESULT: {sum(1 for c in checks if c)}/{len(checks)} checks passed")
            print(f"Screenshots: {ART}")
            return 0
    except Exception as exc:
        print(f"E2E FAILED: {type(exc).__name__}: {exc}")
        if log:
            print("\n".join((ART / "app.log").read_text(encoding="utf-8", errors="replace").splitlines()[-30:]))
        return 1
    finally:
        if KEEP_FIXTURES:
            print("KEEP_FIXTURES=1: leaving the temporary event and rows in the database.")
        else:
            try:
                cleanup()
                print("Temporary dashboard fixtures cleaned up.")
            except Exception as exc:
                print(f"CLEANUP WARNING: {exc}")
        if app and app.poll() is None:
            subprocess.run(["taskkill", "/PID", str(app.pid), "/T", "/F"], capture_output=True)
        if log:
            log.close()


if __name__ == "__main__":
    sys.exit(main())
