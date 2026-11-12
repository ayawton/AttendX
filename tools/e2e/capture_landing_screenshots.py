#!/usr/bin/env python3
"""Capture the real AttendX screens used on the public landing page.

Creates a temporary ongoing event with registrations and attendance, signs in as an organizer
and a student, saves four screenshots into wwwroot/img/landing/, then removes the fixtures.
"""

import os
import subprocess
import sys
import tempfile
import time
import urllib.request
from datetime import datetime, timedelta, timezone
from pathlib import Path

from playwright.sync_api import sync_playwright

REPO = Path(__file__).resolve().parents[2]
BASE = os.environ.get("BASE_URL", "http://127.0.0.1:5199").rstrip("/")
SQL_SERVER = os.environ.get("SQL_SERVER", r"(localdb)\AttendXLocalDB")
SQL_DB = os.environ.get("SQL_DB", "attendx_db")
OUT = REPO / "ASI.Basecode.WebApp" / "wwwroot" / "img" / "landing"
OUT.mkdir(parents=True, exist_ok=True)
LOG = Path(tempfile.gettempdir()) / "attendx-landing-capture.log"

EVENT_TITLE = "Campus Kickoff 2026"
FIXTURE_MARKER = "Landing screenshot fixture"
EVENT_CODE = "EVT-4-CAFE00000001"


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
        with urllib.request.urlopen(BASE + "/Account/Login", timeout=2) as response:
            return response.status == 200
    except Exception:
        return False


def cleanup():
    sql(f"""
DECLARE @eid int = (SELECT TOP 1 id FROM events WHERE description LIKE '{FIXTURE_MARKER}%' ORDER BY id DESC);
IF @eid IS NOT NULL
BEGIN
    DELETE a FROM attendances a JOIN event_registrations r ON r.id = a.registration_id WHERE r.event_id = @eid;
    DELETE FROM event_registrations WHERE event_id = @eid;
    DELETE FROM events WHERE id = @eid;
END
""")


def setup():
    now = datetime.now(timezone.utc).replace(tzinfo=None) + timedelta(hours=8)
    start = (now - timedelta(minutes=30)).strftime("%Y-%m-%d %H:%M:%S")
    end = (now + timedelta(hours=2)).strftime("%Y-%m-%d %H:%M:%S")
    deadline = (now - timedelta(days=1)).strftime("%Y-%m-%d %H:%M:%S")
    title = EVENT_TITLE
    cleanup()
    event_id = int(scalar(f"""
INSERT INTO events (organization_id,title,description,venue,start_time,end_time,registration_deadline,capacity,allow_waitlist,event_qr_code,status,created_time,updated_time)
VALUES (4,N'{title}',N'{FIXTURE_MARKER} - temporary event for landing page screenshots.',N'University Auditorium',
CONVERT(datetime2,'{start}'),CONVERT(datetime2,'{end}'),CONVERT(datetime2,'{deadline}'),120,1,N'{EVENT_CODE}',N'Ongoing',SYSDATETIME(),SYSDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS int);
"""))
    sql(f"""
INSERT INTO event_registrations (event_id,student_id,individual_qr_code,status,created_by,created_time,updated_by,updated_time) VALUES
({event_id},5,N'AXP-{event_id}-5-CAFE00000001',N'Registered',5,SYSDATETIME(),5,SYSDATETIME()),
({event_id},2,N'AXP-{event_id}-2-CAFE00000002',N'Confirmed',2,SYSDATETIME(),2,SYSDATETIME()),
({event_id},3,N'AXP-{event_id}-3-CAFE00000003',N'Registered',3,SYSDATETIME(),3,SYSDATETIME()),
({event_id},4,N'AXP-{event_id}-4-CAFE00000004',N'Registered',4,SYSDATETIME(),4,SYSDATETIME()),
({event_id},7,N'AXP-{event_id}-7-CAFE00000005',N'Registered',7,SYSDATETIME(),7,SYSDATETIME()),
({event_id},8,N'AXP-{event_id}-8-CAFE00000006',N'Waitlisted',8,SYSDATETIME(),8,SYSDATETIME());
""")
    attendance = [
        (5, 10, "Individual_QR", "Present"),
        (2, 5, "Event_QR", "Late"),
        (3, 12, "Manual", "Excused"),
        (4, 8, "Manual", "Absent"),
    ]
    for student_id, minutes, method, status in attendance:
        sql(f"""
INSERT INTO attendances (registration_id,event_id,student_id,check_in_time,attendance_method,status,notes,created_by,created_time,updated_by,updated_time)
SELECT r.id,{event_id},r.student_id,DATEADD(minute,-{minutes},SYSDATETIME()),N'{method}',N'{status}',NULL,NULL,SYSDATETIME(),NULL,SYSDATETIME()
FROM event_registrations r WHERE r.event_id={event_id} AND r.student_id={student_id};
""")
    return event_id


def login(browser, user, password):
    context = browser.new_context(viewport={"width": 1440, "height": 1000}, device_scale_factor=1.5)
    page = context.new_page()
    page.set_default_timeout(25000)
    page.goto(BASE + "/Account/Login", wait_until="domcontentloaded")
    page.fill("#UserId", user)
    page.fill("#Password", password)
    page.click("#loginForm button[type=submit]")
    page.wait_for_url(lambda url: "/Account/Login" not in url)
    page.add_style_tag(content="::-webkit-scrollbar { width: 0; height: 0; } html { scrollbar-width: none; } .sx-flash { display: none !important; }")
    return context, page


def capture(page, path):
    page.screenshot(path=str(OUT / path), full_page=False)
    print(f"saved {OUT / path}")


def main():
    app = None
    log = None
    try:
        if not health():
            env = os.environ.copy()
            env["ASPNETCORE_URLS"] = BASE
            log = open(LOG, "w", encoding="utf-8")
            app = subprocess.Popen(
                ["dotnet", "run", "--project", str(REPO / "ASI.Basecode.WebApp" / "ASI.Basecode.WebApp.csproj"),
                 "--no-build", "--no-launch-profile"],
                cwd=str(REPO), env=env, stdout=log, stderr=subprocess.STDOUT,
                creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if os.name == "nt" else 0)
            for _ in range(70):
                if health():
                    break
                time.sleep(1)
            if not health():
                raise RuntimeError("App did not start")

        event_id = setup()
        print(f"temporary event: {event_id}")

        with sync_playwright() as playwright:
            browser = playwright.chromium.launch(channel="chrome", headless=True)

            organizer_context, organizer = login(browser, "ORG-BSCS-1004", "Al-4223680!")
            organizer.goto(BASE + f"/Organizer/Index?id={event_id}", wait_until="domcontentloaded")
            organizer.add_style_tag(content=".sx-sidebar { display: none !important; } .sx-main { width: 100%; }")
            organizer.locator("main").screenshot(path=str(OUT / "hero-workspace.png"))
            print(f"saved {OUT / 'hero-workspace.png'}")
            organizer.goto(BASE + f"/Organizer/Participants?id={event_id}", wait_until="domcontentloaded")
            capture(organizer, "participants.png")
            organizer.goto(BASE + f"/Organizer/EventQr?id={event_id}", wait_until="domcontentloaded")
            organizer.add_style_tag(content=".sx-notice-info { display: none !important; }")
            organizer.locator(".sx-pass").first.screenshot(path=str(OUT / "event-qr-card.png"))
            print(f"saved {OUT / 'event-qr-card.png'}")
            organizer_context.close()

            student_context, student = login(browser, "18972141", "Al-4223680!")
            student.goto(BASE + f"/Registrations/Pass?id={event_id}", wait_until="domcontentloaded")
            student.locator(".sx-pass").first.screenshot(path=str(OUT / "student-pass-card.png"))
            print(f"saved {OUT / 'student-pass-card.png'}")
            student_context.close()
            browser.close()

        print("Landing screenshots captured.")
        return 0
    except Exception as error:
        print(f"CAPTURE FAILED: {type(error).__name__}: {error}")
        if log:
            print("\n".join(LOG.read_text(encoding="utf-8", errors="replace").splitlines()[-30:]))
        return 1
    finally:
        try:
            cleanup()
            print("Temporary landing fixtures cleaned up.")
        except Exception as error:
            print(f"CLEANUP WARNING: {error}")
        if app and app.poll() is None:
            subprocess.run(["taskkill", "/PID", str(app.pid), "/T", "/F"], capture_output=True)
        if log:
            log.close()


if __name__ == "__main__":
    sys.exit(main())
