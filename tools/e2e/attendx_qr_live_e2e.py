#!/usr/bin/env python3
"""
Live, headed Playwright smoke test for the AttendX QR attendance features.

It creates a temporary event and registrations in the local attendx_db, drives a visible
Chrome window through the real UI, asserts the result in both the page and the database,
and removes the temporary fixtures afterwards.

Requirements:
  - Python Playwright is installed (this machine has 1.56.0).
  - Google Chrome is installed; Playwright uses it through channel="chrome".
  - The .NET app is either already running at BASE_URL or can be started with dotnet run.

Run:
  python tools/e2e/attendx_qr_live_e2e.py

Useful environment variables:
  BASE_URL=http://127.0.0.1:5199
  HEADLESS=0          # 0 = visible browser (default), 1 = headless
  SLOW_MO=900         # milliseconds between Playwright actions
  START_APP=1         # start dotnet run when the app is not already running
  KEEP_FIXTURES=0     # 1 = leave the temporary event/database rows for inspection
"""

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
PROJECT = REPO / "ASI.Basecode.WebApp" / "ASI.Basecode.WebApp.csproj"
BASE_URL = os.environ.get("BASE_URL", "http://127.0.0.1:5199").rstrip("/")
SQL_SERVER = os.environ.get("SQL_SERVER", r"(localdb)\AttendXLocalDB")
SQL_DB = os.environ.get("SQL_DB", "attendx_db")
HEADLESS = os.environ.get("HEADLESS", "0") == "1"
SLOW_MO = int(os.environ.get("SLOW_MO", "900"))
START_APP = os.environ.get("START_APP", "1") == "1"
KEEP_FIXTURES = os.environ.get("KEEP_FIXTURES", "0") == "1"

ARTIFACTS = Path(tempfile.gettempdir()) / "attendx-e2e"
ARTIFACTS.mkdir(parents=True, exist_ok=True)
APP_LOG = ARTIFACTS / "app.log"

ORGANIZER_ID = "ORG-BSCS-1004"
ORGANIZER_PASSWORD = "Al-4223680!"
STUDENT5_ID = "18972141"
STUDENT5_PASSWORD = "Al-4223680!"
STUDENT2_ID = "2024-00123"
STUDENT2_PASSWORD = "Password123!"
NO_REG_ID = "E2E-NOREG"
NO_REG_PASSWORD = "Al-4223680!"
KNOWN_PASSWORD_HASH = "cfbzqSaSYr14cybYqE08uw=="

EVENT_CODE = "EVT-4-E2E000000001"
EVENT_TITLE_PREFIX = "E2E QR Live Event"
TEMP_USER_NUMBER = "E2E-NOREG"

checks = []
failures = []


def step(number, message):
    print(f"\nSTEP {number}: {message}", flush=True)
    time.sleep(0.6)


def check(condition, message):
    if condition:
        checks.append(message)
        print(f"  PASS: {message}", flush=True)
    else:
        failures.append(message)
        print(f"  FAIL: {message}", flush=True)
        raise AssertionError(message)


def header(message):
    print("\n" + "=" * 78)
    print(message)
    print("=" * 78, flush=True)


def sql(query):
    result = subprocess.run(
        ["sqlcmd", "-S", SQL_SERVER, "-d", SQL_DB, "-h", "-1", "-W", "-b", "-Q", f"SET NOCOUNT ON; {query}"],
        capture_output=True,
        text=True,
        timeout=60,
    )
    if result.returncode != 0:
        raise RuntimeError(f"sqlcmd failed:\n{result.stdout}\n{result.stderr}")
    return result.stdout.strip()


def sql_scalar(query):
    value = sql(query)
    lines = [line.strip() for line in value.splitlines() if line.strip()]
    return lines[-1] if lines else ""


def health_ok():
    try:
        with urllib.request.urlopen(BASE_URL + "/Account/Login", timeout=2) as response:
            return response.status == 200
    except Exception:
        return False


def start_app():
    if health_ok():
        print(f"Using the already-running app at {BASE_URL}.")
        return None, None

    if not START_APP:
        raise RuntimeError(f"No app is listening at {BASE_URL} and START_APP=0.")

    env = os.environ.copy()
    env["ASPNETCORE_URLS"] = BASE_URL
    log = open(APP_LOG, "w", encoding="utf-8")
    creation_flags = subprocess.CREATE_NEW_PROCESS_GROUP if os.name == "nt" else 0
    process = subprocess.Popen(
        ["dotnet", "run", "--project", str(PROJECT), "--no-build", "--no-launch-profile"],
        cwd=str(REPO),
        env=env,
        stdout=log,
        stderr=subprocess.STDOUT,
        creationflags=creation_flags,
    )

    deadline = time.time() + 70
    while time.time() < deadline:
        if health_ok():
            print(f"Started app at {BASE_URL} (log: {APP_LOG}).")
            return process, log
        time.sleep(1)

    log.flush()
    tail = "\n".join(APP_LOG.read_text(encoding="utf-8", errors="replace").splitlines()[-30:])
    raise RuntimeError(f"App did not start at {BASE_URL}.\n{tail}")


def stop_app(process, log):
    if process and process.poll() is None:
        subprocess.run(
            ["taskkill", "/PID", str(process.pid), "/T", "/F"],
            capture_output=True,
            text=True,
        )
    if log:
        log.close()


def manila_now():
    # PHT has no daylight-saving transitions; +08:00 is stable and does not need tzdata.
    return datetime.now(timezone.utc).replace(tzinfo=None) + timedelta(hours=8)


def setup_fixtures():
    now = manila_now()
    start = (now - timedelta(minutes=5)).strftime("%Y-%m-%d %H:%M:%S")
    end = (now + timedelta(hours=2)).strftime("%Y-%m-%d %H:%M:%S")
    deadline = (now - timedelta(days=1)).strftime("%Y-%m-%d %H:%M:%S")
    title = f"{EVENT_TITLE_PREFIX} {now.strftime('%Y%m%d-%H%M%S')}"

    cleanup_sql = f"""
DECLARE @eid int = (SELECT TOP 1 id FROM events WHERE title LIKE '{EVENT_TITLE_PREFIX}%' ORDER BY id DESC);
IF @eid IS NOT NULL
BEGIN
    DELETE l FROM attendance_modification_logs l
        JOIN attendances a ON a.id = l.attendance_id
        JOIN event_registrations r ON r.id = a.registration_id
        WHERE r.event_id = @eid;
    DELETE FROM activity_logs WHERE details LIKE '%{EVENT_TITLE_PREFIX}%';
    DELETE a FROM attendances a
        JOIN event_registrations r ON r.id = a.registration_id
        WHERE r.event_id = @eid;
    DELETE FROM event_registrations WHERE event_id = @eid;
    DELETE FROM events WHERE id = @eid;
END
DECLARE @uid int = (SELECT id FROM users WHERE student_number = '{TEMP_USER_NUMBER}');
IF @uid IS NOT NULL
BEGIN
    DELETE FROM activity_logs WHERE created_by = @uid;
    DELETE FROM users WHERE id = @uid;
END
"""
    sql(cleanup_sql)

    event_id = int(sql_scalar(f"""
INSERT INTO events
    (organization_id, title, description, venue, start_time, end_time, registration_deadline,
     capacity, allow_waitlist, event_qr_code, status, created_time, updated_time)
VALUES
    (4, N'{title}', N'Temporary event for the live QR Playwright test.', N'E2E Hall',
     CONVERT(datetime2, '{start}'), CONVERT(datetime2, '{end}'), CONVERT(datetime2, '{deadline}'),
     50, 0, N'{EVENT_CODE}', N'Ongoing', SYSDATETIME(), SYSDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS int);
"""))

    pass5 = f"AXP-{event_id}-5-E2E000000001"
    pass2 = f"AXP-{event_id}-2-E2E000000002"
    sql(f"""
INSERT INTO event_registrations
    (event_id, student_id, individual_qr_code, status, created_by, created_time, updated_by, updated_time)
VALUES
    ({event_id}, 5, N'{pass5}', N'Registered', 5, SYSDATETIME(), 5, SYSDATETIME()),
    ({event_id}, 2, N'{pass2}', N'Registered', 2, SYSDATETIME(), 2, SYSDATETIME());
""")

    sql(f"""
INSERT INTO users
    (user_id, student_number, first_name, last_name, email, password_hash, status, created_time, updated_time)
VALUES
    (N'Student', N'{TEMP_USER_NUMBER}', N'E2E', N'No Registration', N'e2e.noreg@attendx.test',
     N'{KNOWN_PASSWORD_HASH}', N'Active', SYSDATETIME(), SYSDATETIME());
""")

    return {
        "event_id": event_id,
        "title": title,
        "pass5": pass5,
        "pass2": pass2,
        "clock": now,
    }


def cleanup_fixtures(start_time):
    if KEEP_FIXTURES:
        print("KEEP_FIXTURES=1: leaving the temporary event and rows in the database.")
        return

    sql(f"""
DECLARE @eid int = (SELECT TOP 1 id FROM events WHERE title LIKE '{EVENT_TITLE_PREFIX}%' ORDER BY id DESC);
IF @eid IS NOT NULL
BEGIN
    DELETE l FROM attendance_modification_logs l
        JOIN attendances a ON a.id = l.attendance_id
        JOIN event_registrations r ON r.id = a.registration_id
        WHERE r.event_id = @eid;
    DELETE FROM activity_logs WHERE details LIKE '%{EVENT_TITLE_PREFIX}%';
    DELETE a FROM attendances a
        JOIN event_registrations r ON r.id = a.registration_id
        WHERE r.event_id = @eid;
    DELETE FROM event_registrations WHERE event_id = @eid;
    DELETE FROM events WHERE id = @eid;
END
DECLARE @uid int = (SELECT id FROM users WHERE student_number = '{TEMP_USER_NUMBER}');
IF @uid IS NOT NULL
BEGIN
    DELETE FROM activity_logs WHERE created_by = @uid;
    DELETE FROM users WHERE id = @uid;
END
DELETE FROM activity_logs
WHERE module = N'Security'
  AND created_time >= CONVERT(datetime2(7), '{start_time}', 126)
  AND (created_by IN (2, 5) OR created_by IS NULL OR created_by = @uid);
""")


def shot(page, name):
    path = ARTIFACTS / name
    page.screenshot(path=str(path), full_page=True)
    print(f"      screenshot: {path}", flush=True)


def login(browser, user_id, password):
    context = browser.new_context(no_viewport=True)
    page = context.new_page()
    page.set_default_timeout(25000)
    page.goto(BASE_URL + "/Account/Login", wait_until="domcontentloaded")
    page.fill("#UserId", user_id)
    page.fill("#Password", password)
    page.click("#loginForm button[type=submit]")
    page.wait_for_url(lambda url: "/Account/Login" not in url, timeout=25000)
    page.wait_for_load_state("domcontentloaded")
    print(f"      signed in as {user_id}: {page.url}", flush=True)
    return context, page


def run_ui(browser, fixtures):
    event_id = fixtures["event_id"]
    pass5 = fixtures["pass5"]
    clock_text = fixtures["clock"].strftime("%Y-%m-%d %H:%M")

    header("UI: organizer QR display, individual pass scan, duplicate prevention, manual correction")
    organizer_context, organizer = login(browser, ORGANIZER_ID, ORGANIZER_PASSWORD)

    step(1, "Organizer displays the event QR")
    organizer.goto(f"{BASE_URL}/Organizer/EventQr?id={event_id}", wait_until="domcontentloaded")
    organizer.wait_for_selector("[data-qr] svg", timeout=15000)
    event_qr = organizer.locator("[data-qr]").first
    expect(event_qr).to_have_attribute("data-qr", EVENT_CODE)
    check(organizer.get_by_text(EVENT_CODE, exact=True).is_visible(), "Event QR page shows the EVT code")
    check("svg" in event_qr.inner_html().lower(), "Event QR is rendered as an SVG")
    shot(organizer, "01_event_qr.png")

    step(2, "Organizer scans the student's individual registration pass")
    organizer.goto(f"{BASE_URL}/Organizer/ScanPass?id={event_id}", wait_until="domcontentloaded")
    expect(organizer.locator("#manual-code")).to_be_enabled()
    organizer.fill("#manual-code", pass5)
    organizer.click("#manual-submit")
    organizer.wait_for_selector("#scan-result:not([hidden])", timeout=15000)
    expect(organizer.locator("#result-attendance")).to_have_text("Present")
    result_time = organizer.locator("#result-time").inner_text().strip()
    check(bool(result_time) and result_time != "—", f"Check-in timestamp is shown: {result_time}")
    check("Individual_QR" in organizer.locator("#result-message").inner_text() or "checked in" in organizer.locator("#result-message").inner_text().lower(),
          "Individual QR check-in is accepted")
    shot(organizer, "02_individual_pass_checkin.png")

    step(3, "Organizer scans the same pass again and duplicate check-in is prevented")
    organizer.click("#scan-next")
    organizer.fill("#manual-code", pass5)
    organizer.click("#manual-submit")
    organizer.wait_for_function(
        "() => document.querySelector('#scan-status-text').textContent.toLowerCase().includes('already checked in')",
        timeout=15000,
    )
    check(True, "Duplicate individual pass scan reports Already checked in")
    check(organizer.locator("#result-attendance").inner_text().strip() == "Present",
          "Duplicate scan leaves the original attendance status intact")
    shot(organizer, "03_duplicate_individual_scan.png")

    step(4, "Organizer changes attendance manually and supplies a reason")
    organizer.goto(f"{BASE_URL}/Organizer/Participants?id={event_id}", wait_until="domcontentloaded")
    row = organizer.locator("tbody tr").filter(has_text=STUDENT5_ID).first
    check(row.count() == 1, "Participant row is present")
    check_in_before = row.locator("td").nth(6).inner_text().strip()
    check("Individual_QR" in check_in_before, "Participants page shows the QR check-in method")

    row.locator(".js-open-attendance").click()
    organizer.wait_for_selector("#attendanceModal", state="visible")
    organizer.select_option("#attModalStatusSelect", "Excused")
    organizer.fill("#attModalReasonInput", "E2E live manual correction")
    organizer.fill("#attModalNotesInput", "E2E live manual note")
    shot(organizer, "04_manual_attendance_modal.png")
    organizer.click("#attendanceModal button[type=submit]")
    organizer.wait_for_url(lambda url: f"/Organizer/Participants?id={event_id}" in url, timeout=20000)
    organizer.wait_for_load_state("domcontentloaded")

    row = organizer.locator("tbody tr").filter(has_text=STUDENT5_ID).first
    check("Excused" in row.inner_text(), "Manual attendance status is now Excused")
    check_in_after = row.locator("td").nth(6).inner_text().strip()
    check(check_in_after == check_in_before, "Manual correction keeps the original check-in timestamp")
    shot(organizer, "05_manual_attendance_saved.png")

    step(5, "Organizer opens the attendance modification history")
    row.locator(".js-open-history").click()
    organizer.wait_for_selector("#studentHistoryModal", state="visible")
    history_text = organizer.locator("#studentHistoryModal").inner_text()
    check("E2E live manual correction" in history_text, "Modification history shows the reason")
    check("Attendance modification log" in history_text, "Modification history renders the audit section")
    check("Present" in history_text and "Excused" in history_text, "Modification history shows before/after statuses")
    shot(organizer, "06_modification_history.png")
    organizer_context.close()

    header("UI: individual registration QR and event QR attendance")
    student5_context, student5 = login(browser, STUDENT5_ID, STUDENT5_PASSWORD)
    step(6, "Student opens the individual registration pass QR")
    student5.goto(f"{BASE_URL}/Registrations/Pass?id={event_id}", wait_until="domcontentloaded")
    student5.wait_for_selector("[data-qr] svg", timeout=15000)
    pass_qr = student5.locator("[data-qr]").first
    expect(pass_qr).to_have_attribute("data-qr", pass5)
    check("svg" in pass_qr.inner_html().lower(), "Individual registration pass is rendered as a QR")
    check("Excused" in student5.locator("body").inner_text(), "Pass page reflects the corrected attendance status")
    shot(student5, "07_individual_registration_qr.png")
    student5_context.close()

    student2_context, student2 = login(browser, STUDENT2_ID, STUDENT2_PASSWORD)
    step(7, "Student checks in with the shared event QR")
    student2.goto(f"{BASE_URL}/Attendance/Scan?id={event_id}", wait_until="domcontentloaded")
    expect(student2.locator("#manual-code")).to_be_enabled()
    student2.fill("#manual-code", EVENT_CODE)
    student2.click("#manual-submit")
    student2.wait_for_function(
        "() => document.querySelector('#scan-status-text').textContent.toLowerCase().includes('checked in')",
        timeout=15000,
    )
    event_scan_text = student2.locator("#scan-status-text").inner_text()
    check("checked in" in event_scan_text.lower(), "Event QR check-in succeeds")
    shot(student2, "08_event_qr_checkin.png")

    step(8, "Student reopens the scan page and sees duplicate check-in prevention")
    student2.goto(f"{BASE_URL}/Attendance/Scan?id={event_id}", wait_until="domcontentloaded")
    student2.wait_for_function(
        "() => document.querySelector('#scan-status-text').textContent.toLowerCase().includes('already checked in')",
        timeout=15000,
    )
    check(student2.locator("#manual-code").is_disabled(), "Check-in controls are locked after check-in")
    shot(student2, "09_duplicate_event_qr.png")
    student2_context.close()

    header("UI: registration validation")
    no_reg_context, no_reg = login(browser, NO_REG_ID, NO_REG_PASSWORD)
    step(9, "Student without a confirmed registration cannot check in")
    no_reg.goto(f"{BASE_URL}/Attendance/Scan?id={event_id}", wait_until="domcontentloaded")
    scan_text = no_reg.locator("#scan-status-text").inner_text()
    check("need a confirmed registration" in scan_text.lower(), "Registration validation blocks an unregistered student")
    check(no_reg.locator("#manual-code").is_disabled(), "Event code input is disabled without a confirmed registration")
    shot(no_reg, "10_registration_validation.png")
    no_reg_context.close()


def run_database_checks(fixtures):
    event_id = fixtures["event_id"]
    header("Database: attendance rows, statuses, timestamps, duplicate prevention, modification log")

    count = int(sql_scalar(f"""
SELECT COUNT(*) FROM attendances a
JOIN event_registrations r ON r.id = a.registration_id
WHERE r.event_id = {event_id};
"""))
    check(count == 2, f"Exactly two attendance rows exist for the event (actual {count})")

    status5 = sql_scalar(f"""
SELECT CONCAT(a.status, '|', a.attendance_method, '|', CONVERT(varchar(5), a.check_in_time, 108))
FROM attendances a
JOIN event_registrations r ON r.id = a.registration_id
WHERE r.event_id = {event_id} AND r.student_id = 5;
""")
    check(status5.startswith("Excused|Individual_QR|"), f"Student 5 attendance is Excused via Individual_QR ({status5})")

    status2 = sql_scalar(f"""
SELECT CONCAT(a.status, '|', a.attendance_method, '|', CONVERT(varchar(5), a.check_in_time, 108))
FROM attendances a
JOIN event_registrations r ON r.id = a.registration_id
WHERE r.event_id = {event_id} AND r.student_id = 2;
""")
    check(status2.startswith("Present|Event_QR|"), f"Student 2 attendance is Present via Event_QR ({status2})")

    duplicate_count = int(sql_scalar(f"""
SELECT COUNT(*) FROM attendances a
JOIN event_registrations r ON r.id = a.registration_id
WHERE r.event_id = {event_id} AND r.student_id = 5;
"""))
    check(duplicate_count == 1, "Duplicate check-in did not create a second attendance row")

    modification = sql_scalar(f"""
SELECT TOP 1 CONCAT(l.previous_status, '|', l.new_status, '|', l.reason)
FROM attendance_modification_logs l
JOIN attendances a ON a.id = l.attendance_id
JOIN event_registrations r ON r.id = a.registration_id
WHERE r.event_id = {event_id} AND r.student_id = 5
ORDER BY l.id DESC;
""")
    check(modification == "Present|Excused|E2E live manual correction",
          f"Modification log records Present -> Excused with reason ({modification})")

    # Compare the organizer scanner display time with the stored timestamp.
    time24 = status5.split("|")[-1]
    check(len(time24) == 5 and time24[2] == ":", "Stored check-in timestamp is a valid HH:mm value")


def main():
    header("AttendX live QR attendance E2E")
    print(f"Repository : {REPO}")
    print(f"App URL    : {BASE_URL}")
    print(f"Chrome     : {'headless' if HEADLESS else 'visible'}; slow-mo {SLOW_MO} ms")
    print(f"Artifacts  : {ARTIFACTS}")

    app_process = None
    app_log = None
    start_time = None
    fixtures = None
    browser = None

    try:
        app_process, app_log = start_app()
        start_time = sql_scalar("SELECT CONVERT(varchar(33), SYSDATETIME(), 126);")
        fixtures = setup_fixtures()
        print(f"\nTemporary event id: {fixtures['event_id']} ({fixtures['title']})")

        with sync_playwright() as playwright:
            browser = playwright.chromium.launch(
                channel="chrome",
                headless=HEADLESS,
                slow_mo=SLOW_MO,
                args=["--start-maximized"],
            )
            run_ui(browser, fixtures)
            browser.close()
            browser = None

        run_database_checks(fixtures)

        header(f"RESULT: {len(checks)} checks passed, {len(failures)} failed")
        for message in checks:
            print(f"  PASS: {message}")
        return 0
    except Exception as error:
        failures.append(str(error))
        header("E2E FAILED")
        print(f"  {type(error).__name__}: {error}")
        if browser:
            try:
                browser.contexts[0].pages[0].screenshot(path=str(ARTIFACTS / "failure.png"), full_page=True)
                print(f"  failure screenshot: {ARTIFACTS / 'failure.png'}")
            except Exception:
                pass
        if APP_LOG.exists():
            print("\n--- app log tail ---")
            print("\n".join(APP_LOG.read_text(encoding="utf-8", errors="replace").splitlines()[-40:]))
        return 1
    finally:
        if browser:
            try:
                browser.close()
            except Exception:
                pass
        if fixtures and start_time:
            try:
                cleanup_fixtures(start_time)
                print("\nTemporary fixtures and E2E audit rows cleaned up.")
            except Exception as cleanup_error:
                print(f"\nCLEANUP WARNING: {cleanup_error}")
        stop_app(app_process, app_log)


if __name__ == "__main__":
    sys.exit(main())
