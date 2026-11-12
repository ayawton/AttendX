import os
import subprocess
import sys
import tempfile
import time
import urllib.request
from datetime import datetime, timedelta, timezone
from pathlib import Path

from playwright.sync_api import expect, sync_playwright

REPO = Path(__file__).resolve().parents[2]
BASE = os.environ.get("BASE_URL", "http://127.0.0.1:5199").rstrip("/")
SQL_SERVER = os.environ.get("SQL_SERVER", r"(localdb)\AttendXLocalDB")
SQL_DB = os.environ.get("SQL_DB", "attendx_db")
SLOW_MO = int(os.environ.get("SLOW_MO", "600"))
HEADLESS = os.environ.get("HEADLESS", "0") == "1"
ART = Path(tempfile.gettempdir()) / "attendx-qr-e2e"
ART.mkdir(parents=True, exist_ok=True)
EVENT_CODE = "EVT-4-BEEF00000001"
TITLE_PREFIX = "E2E QR Live Event"
TEMP_USER = "E2E-QR-NOREG"
HASH = "cfbzqSaSYr14cybYqE08uw=="


def sql(query):
    r = subprocess.run(["sqlcmd", "-S", SQL_SERVER, "-d", SQL_DB, "-h", "-1", "-W", "-b", "-Q", f"SET NOCOUNT ON; {query}"],
                       capture_output=True, text=True, timeout=60)
    if r.returncode != 0:
        raise RuntimeError(r.stdout + "\n" + r.stderr)
    return r.stdout.strip()


def scalar(query):
    lines = [x.strip() for x in sql(query).splitlines() if x.strip()]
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
    DELETE a FROM attendances a JOIN event_registrations r ON r.id=a.registration_id WHERE r.event_id=@eid;
    DELETE FROM event_registrations WHERE event_id=@eid;
    DELETE FROM events WHERE id=@eid;
END
DECLARE @uid int = (SELECT id FROM users WHERE student_number='{TEMP_USER}');
IF @uid IS NOT NULL
BEGIN
    DELETE FROM activity_logs WHERE created_by=@uid;
    DELETE FROM users WHERE id=@uid;
END
""")


def setup():
    now = datetime.now(timezone.utc).replace(tzinfo=None) + timedelta(hours=8)
    start = (now - timedelta(minutes=5)).strftime("%Y-%m-%d %H:%M:%S")
    end = (now + timedelta(hours=2)).strftime("%Y-%m-%d %H:%M:%S")
    deadline = (now - timedelta(days=1)).strftime("%Y-%m-%d %H:%M:%S")
    title = f"{TITLE_PREFIX} {now.strftime('%Y%m%d-%H%M%S')}"
    cleanup()
    eid = int(scalar(f"""
INSERT INTO events (organization_id,title,description,venue,start_time,end_time,registration_deadline,capacity,allow_waitlist,event_qr_code,status,created_time,updated_time)
VALUES (4,N'{title}',N'QR branch live verification',N'QR Hall',CONVERT(datetime2,'{start}'),CONVERT(datetime2,'{end}'),CONVERT(datetime2,'{deadline}'),50,0,N'{EVENT_CODE}',N'Ongoing',SYSDATETIME(),SYSDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS int);
"""))
    pass5 = f"AXP-{eid}-5-BEEF00000001"
    pass2 = f"AXP-{eid}-2-BEEF00000002"
    sql(f"""
INSERT INTO event_registrations (event_id,student_id,individual_qr_code,status,created_by,created_time,updated_by,updated_time) VALUES
({eid},5,N'{pass5}',N'Registered',5,SYSDATETIME(),5,SYSDATETIME()),
({eid},2,N'{pass2}',N'Registered',2,SYSDATETIME(),2,SYSDATETIME());
INSERT INTO users (user_id,student_number,first_name,last_name,email,password_hash,status,created_time,updated_time)
VALUES (N'Student',N'{TEMP_USER}',N'No',N'Registration',N'e2e.qr.noreg@attendx.test',N'{HASH}',N'Active',SYSDATETIME(),SYSDATETIME());
""")
    return eid, pass5, pass2


def shot(page, name):
    page.screenshot(path=str(ART / name), full_page=True)
    print(f"screenshot: {ART / name}")


def login(browser, user, password):
    ctx = browser.new_context(no_viewport=True)
    page = ctx.new_page()
    page.set_default_timeout(20000)
    page.goto(BASE + "/Account/Login")
    page.fill("#UserId", user)
    page.fill("#Password", password)
    page.click("#loginForm button[type=submit]")
    page.wait_for_url(lambda u: "/Account/Login" not in u)
    return ctx, page


def main():
    app = None
    log = None
    checks = 0
    try:
        if not health():
            env = os.environ.copy()
            env["ASPNETCORE_URLS"] = BASE
            log = open(ART / "app.log", "w", encoding="utf-8")
            app = subprocess.Popen(["dotnet", "run", "--project", str(REPO / "ASI.Basecode.WebApp" / "ASI.Basecode.WebApp.csproj"),
                                    "--no-build", "--no-launch-profile"], cwd=str(REPO), env=env,
                                   stdout=log, stderr=subprocess.STDOUT,
                                   creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if os.name == "nt" else 0)
            for _ in range(70):
                if health():
                    break
                time.sleep(1)
            if not health():
                raise RuntimeError("App did not start")
        eid, pass5, pass2 = setup()
        print(f"Temporary QR event: {eid}")

        with sync_playwright() as p:
            browser = p.chromium.launch(channel="chrome", headless=HEADLESS, slow_mo=SLOW_MO, args=["--start-maximized"])
            org_ctx, org = login(browser, "ORG-BSCS-1004", "Al-4223680!")

            org.goto(BASE + f"/Organizer/EventQr?id={eid}", wait_until="domcontentloaded")
            org.wait_for_selector("[data-qr] svg")
            expect(org.locator("[data-qr]").first).to_have_attribute("data-qr", EVENT_CODE)
            assert org.get_by_text(EVENT_CODE, exact=True).is_visible()
            print("PASS: event QR is rendered and shows the code")
            checks += 1
            shot(org, "01_event_qr.png")

            org.goto(BASE + f"/Organizer/ScanPass?id={eid}", wait_until="domcontentloaded")
            expect(org.locator("#manual-code")).to_be_enabled()
            org.fill("#manual-code", pass5)
            org.click("#manual-submit")
            org.wait_for_selector("#scan-result:not([hidden])")
            expect(org.locator("#result-attendance")).to_have_text("Present")
            result_time = org.locator("#result-time").inner_text().strip()
            assert result_time and result_time != "—"
            print(f"PASS: individual pass scan records Present at {result_time}")
            checks += 1
            shot(org, "02_individual_pass_scan.png")

            org.click("#scan-next")
            org.fill("#manual-code", pass5)
            org.click("#manual-submit")
            org.wait_for_function("() => document.querySelector('#scan-status-text').textContent.toLowerCase().includes('already checked in')")
            assert org.locator("#result-attendance").inner_text().strip() == "Present"
            print("PASS: duplicate pass scan is rejected")
            checks += 1
            shot(org, "03_duplicate_pass_scan.png")

            org.goto(BASE + f"/Organizer/Participants?id={eid}", wait_until="domcontentloaded")
            row = org.locator("tbody tr").filter(has_text="18972141").first
            before = row.locator("td").nth(6).inner_text().strip()
            assert "Individual_QR" in before
            row.locator(".js-open-attendance").click()
            org.wait_for_selector("#attendanceModal", state="visible")
            org.select_option("#attModalStatusSelect", "Excused")
            org.fill("#attModalNotesInput", "QR branch live manual correction")
            shot(org, "04_manual_attendance_modal.png")
            org.click("#attendanceModal button[type=submit]")
            org.wait_for_url(lambda u: f"/Organizer/Participants?id={eid}" in u)
            org.wait_for_load_state("domcontentloaded")
            row = org.locator("tbody tr").filter(has_text="18972141").first
            assert "Excused" in row.inner_text()
            after = row.locator("td").nth(6).inner_text().strip()
            assert after == before, (before, after)
            print("PASS: manual attendance records Excused and preserves the timestamp")
            checks += 1
            shot(org, "05_manual_attendance_saved.png")
            org_ctx.close()

            s5_ctx, s5 = login(browser, "18972141", "Al-4223680!")
            s5.goto(BASE + f"/Registrations/Pass?id={eid}", wait_until="domcontentloaded")
            s5.wait_for_selector("[data-qr] svg")
            expect(s5.locator("[data-qr]").first).to_have_attribute("data-qr", pass5)
            assert "Excused" in s5.locator("body").inner_text()
            print("PASS: individual registration QR renders and reflects Excused")
            checks += 1
            shot(s5, "06_individual_pass_qr.png")
            s5_ctx.close()

            s2_ctx, s2 = login(browser, "2024-00123", "Password123!")
            s2.goto(BASE + f"/Attendance/Scan?id={eid}", wait_until="domcontentloaded")
            expect(s2.locator("#manual-code")).to_be_enabled()
            s2.fill("#manual-code", EVENT_CODE)
            s2.click("#manual-submit")
            s2.wait_for_function("() => document.querySelector('#scan-status-text').textContent.toLowerCase().includes('checked in')")
            print("PASS: event QR check-in succeeds")
            checks += 1
            shot(s2, "07_event_qr_checkin.png")

            s2.goto(BASE + f"/Attendance/Scan?id={eid}", wait_until="domcontentloaded")
            s2.wait_for_function("() => document.querySelector('#scan-status-text').textContent.toLowerCase().includes('already checked in')")
            assert s2.locator("#manual-code").is_disabled()
            print("PASS: duplicate event QR check-in is blocked")
            checks += 1
            shot(s2, "08_duplicate_event_qr.png")
            s2_ctx.close()

            nr_ctx, nr = login(browser, TEMP_USER, "Al-4223680!")
            nr.goto(BASE + f"/Attendance/Scan?id={eid}", wait_until="domcontentloaded")
            text = nr.locator("#scan-status-text").inner_text().lower()
            assert "need a confirmed registration" in text
            assert nr.locator("#manual-code").is_disabled()
            print("PASS: registration validation blocks an unregistered student")
            checks += 1
            shot(nr, "09_registration_validation.png")
            nr_ctx.close()
            browser.close()

        count = int(scalar(f"SELECT COUNT(*) FROM attendances a JOIN event_registrations r ON r.id=a.registration_id WHERE r.event_id={eid};"))
        s5row = scalar(f"SELECT CONCAT(a.status,'|',a.attendance_method,'|',CONVERT(varchar(5),a.check_in_time,108)) FROM attendances a JOIN event_registrations r ON r.id=a.registration_id WHERE r.event_id={eid} AND r.student_id=5;")
        s2row = scalar(f"SELECT CONCAT(a.status,'|',a.attendance_method,'|',CONVERT(varchar(5),a.check_in_time,108)) FROM attendances a JOIN event_registrations r ON r.id=a.registration_id WHERE r.event_id={eid} AND r.student_id=2;")
        s5count = int(scalar(f"SELECT COUNT(*) FROM attendances a JOIN event_registrations r ON r.id=a.registration_id WHERE r.event_id={eid} AND r.student_id=5;"))
        assert count == 2, count
        assert s5row.startswith("Excused|Individual_QR|"), s5row
        assert s2row.startswith("Present|Event_QR|"), s2row
        assert s5count == 1, s5count
        print(f"PASS: database rows are correct ({s5row}) and ({s2row})")
        checks += 4
        print(f"RESULT: {checks} checks passed")
        return 0
    except Exception as exc:
        print(f"E2E FAILED: {type(exc).__name__}: {exc}")
        if log:
            print("\n".join((ART / "app.log").read_text(encoding="utf-8", errors="replace").splitlines()[-40:]))
        return 1
    finally:
        try:
            cleanup()
            print("Temporary QR fixtures cleaned up.")
        except Exception as exc:
            print(f"CLEANUP WARNING: {exc}")
        if app and app.poll() is None:
            subprocess.run(["taskkill", "/PID", str(app.pid), "/T", "/F"], capture_output=True)
        if log:
            log.close()


if __name__ == "__main__":
    sys.exit(main())
