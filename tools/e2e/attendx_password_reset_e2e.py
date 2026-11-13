"""
Visible Playwright smoke test for AttendX account recovery / password resets.

It starts the app on a dedicated port, creates temporary fixtures (admin, two students,
one organization), and walks through:

  1. Student with temporary (TEST) answers -> wrong answer handling -> pending approval.
  2. Status lookup while pending.
  3. Admin approves the student request.
  4. Student signs in with the new password and the old password is rejected.
  5. Student replaces the temporary recovery questions from Profile.
  6. Student with real answers resets immediately (no admin queue).
  7. Organization answers TEST -> pending approval -> admin approves -> organization signs in.
  8. Student with no questions submits a fallback request -> admin rejects -> status shows reason.
  9. New student registration stores three real (non-temporary) answers.

Run from the repository root:

    python tools/e2e/attendx_password_reset_e2e.py

Environment:
    HEADLESS=1        run without a visible window
    SLOW_MO=800       slow the visible browser down (ms per action)
    START_APP=0       use an app already running at BASE_URL
    BASE_URL=...      default http://127.0.0.1:5299
    KEEP_FIXTURES=1   leave the temporary database rows behind
"""

import os
import re
import subprocess
import sys
import tempfile
import time
import urllib.request
from pathlib import Path

from playwright.sync_api import expect, sync_playwright

REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "ASI.Basecode.WebApp" / "ASI.Basecode.WebApp.csproj"
BASE = os.environ.get("BASE_URL", "http://127.0.0.1:5299").rstrip("/")
SQL_SERVER = os.environ.get("SQL_SERVER", r"(localdb)\AttendXLocalDB")
SQL_DB = os.environ.get("SQL_DB", "attendx_db")
SLOW_MO = int(os.environ.get("SLOW_MO", "650"))
HEADLESS = os.environ.get("HEADLESS", "0") == "1"
START_APP = os.environ.get("START_APP", "1") == "1"
KEEP_FIXTURES = os.environ.get("KEEP_FIXTURES", "0") == "1"

ART = Path(tempfile.gettempdir()) / "attendx-password-reset-e2e"
ART.mkdir(parents=True, exist_ok=True)
APP_LOG = ART / "app.log"

# The repository's seeded password hash for "Al-4223680!".
KNOWN_HASH = "cfbzqSaSYr14cybYqE08uw=="
KNOWN_PASSWORD = "Al-4223680!"

ADMIN_LOGIN = "ADMIN-RESET-E2E"
ADMIN_EMAIL = "e2e.reset.admin@attendx.test"
STUDENT_LOGIN = "E2E-RESET-001"
STUDENT_EMAIL = "e2e.reset.student@attendx.test"
NO_QUESTIONS_LOGIN = "E2E-RESET-NOQ"
NO_QUESTIONS_EMAIL = "e2e.reset.noq@attendx.test"
ORG_LOGIN = "ORG-E2E-9001"
ORG_EMAIL = "e2e.reset.org@attendx.test"
REG_LOGIN = "E2E-REG-001"
REG_EMAIL = "e2e.reg.001@attendx.test"

NEW_STUDENT_PASSWORD = "StudentNewPass1"
NEW_STUDENT_PASSWORD_2 = "StudentNewPass2"
NEW_ORG_PASSWORD = "OrgNewPass1"
NEW_NOQ_PASSWORD = "NoQNewPass1"
NEW_REG_PASSWORD = "RegPass123"

ANSWERS = ["alpha", "bravo", "charlie"]
RESULTS = []


def sql(query):
    result = subprocess.run(
        ["sqlcmd", "-S", SQL_SERVER, "-d", SQL_DB, "-h", "-1", "-W", "-b", "-Q", f"SET NOCOUNT ON; {query}"],
        capture_output=True, text=True, timeout=90)
    if result.returncode != 0:
        raise RuntimeError("sqlcmd failed:\n" + result.stdout + "\n" + result.stderr)
    return result.stdout.strip()


def scalar(query):
    lines = [line.strip() for line in sql(query).splitlines() if line.strip()]
    return lines[-1] if lines else ""


def check(ok, message):
    RESULTS.append((bool(ok), message))
    print(("PASS: " if ok else "FAIL: ") + message)


def shot(page, name):
    path = ART / name
    page.screenshot(path=str(path), full_page=True)
    print(f"screenshot: {path}")


def health():
    try:
        with urllib.request.urlopen(BASE + "/Account/Login", timeout=2) as response:
            return response.status == 200
    except Exception:
        return False


def cleanup_fixtures():
    sql(f"""
DECLARE @admin int = (SELECT id FROM users WHERE student_number = '{ADMIN_LOGIN}');
DECLARE @sid int = (SELECT id FROM users WHERE student_number = '{STUDENT_LOGIN}');
DECLARE @noq int = (SELECT id FROM users WHERE student_number = '{NO_QUESTIONS_LOGIN}');
DECLARE @reg int = (SELECT id FROM users WHERE student_number = '{REG_LOGIN}');
DECLARE @oid int = (SELECT id FROM organizations WHERE organization_id = '{ORG_LOGIN}');

DELETE FROM password_reset_requests
 WHERE user_id IN (@sid, @noq, @reg) OR organization_id = @oid OR reviewed_by = @admin;
DELETE FROM password_reset_attempts
 WHERE user_id IN (@sid, @noq, @reg) OR organization_id = @oid;
DELETE FROM account_security_answers
 WHERE user_id IN (@sid, @noq, @reg) OR organization_id = @oid;
DELETE FROM notifications WHERE user_id IN (@sid, @noq, @reg);
DELETE FROM organization_members WHERE user_id IN (@sid, @noq, @reg);
DELETE FROM activity_logs
 WHERE created_by IN (@admin, @sid, @noq, @reg)
    OR details LIKE '%{STUDENT_LOGIN}%'
    OR details LIKE '%{NO_QUESTIONS_LOGIN}%'
    OR details LIKE '%{ORG_LOGIN}%'
    OR details LIKE '%{REG_LOGIN}%';
DELETE FROM users WHERE id IN (@admin, @sid, @noq, @reg);
DELETE FROM organizations WHERE id = @oid;
""")


def setup_fixtures():
    cleanup_fixtures()
    sql(f"""
INSERT INTO users (user_id, student_number, first_name, last_name, email, password_hash, status, created_time, updated_time)
VALUES ('Admin', '{ADMIN_LOGIN}', 'E2E', 'Admin', '{ADMIN_EMAIL}', '{KNOWN_HASH}', 'Active', SYSDATETIME(), SYSDATETIME());

INSERT INTO users (user_id, student_number, first_name, last_name, email, password_hash, status, created_time, updated_time)
VALUES ('Student', '{STUDENT_LOGIN}', 'E2E', 'Recovery', '{STUDENT_EMAIL}', '{KNOWN_HASH}', 'Active', SYSDATETIME(), SYSDATETIME());

INSERT INTO users (user_id, student_number, first_name, last_name, email, password_hash, status, created_time, updated_time)
VALUES ('Student', '{NO_QUESTIONS_LOGIN}', 'E2E', 'NoQuestions', '{NO_QUESTIONS_EMAIL}', '{KNOWN_HASH}', 'Active', SYSDATETIME(), SYSDATETIME());

INSERT INTO organizations (name, description, status, organization_id, course, contact_email, password_hash, admin_first_name, admin_last_name, created_time, updated_time)
VALUES ('E2E Recovery Organization', 'Temporary organization used by the password reset smoke test.', 'Active', '{ORG_LOGIN}', 'Bachelor of Science in Computer Science', '{ORG_EMAIL}', '{KNOWN_HASH}', 'E2E', 'Org', SYSDATETIME(), SYSDATETIME());

DECLARE @h nvarchar(255) = (SELECT TOP 1 answer_hash FROM account_security_answers WHERE is_temporary = 1 ORDER BY id);
IF @h IS NULL
    THROW 51000, 'No temporary TEST answer hash exists to copy. Start the app once in Development so the legacy backfill runs.', 1;

DECLARE @sid int = (SELECT id FROM users WHERE student_number = '{STUDENT_LOGIN}');
DECLARE @oid int = (SELECT id FROM organizations WHERE organization_id = '{ORG_LOGIN}');

INSERT INTO account_security_answers
    (account_type, user_id, organization_id, question_id, answer_hash, position, is_temporary, created_time, updated_time)
SELECT 'User', @sid, NULL, q.id, @h,
       ROW_NUMBER() OVER (ORDER BY q.sort_order), 1, SYSDATETIME(), SYSDATETIME()
FROM (SELECT TOP 3 id, sort_order FROM security_questions WHERE is_active = 1 ORDER BY sort_order) q;

INSERT INTO account_security_answers
    (account_type, user_id, organization_id, question_id, answer_hash, position, is_temporary, created_time, updated_time)
SELECT 'Organization', NULL, @oid, q.id, @h,
       ROW_NUMBER() OVER (ORDER BY q.sort_order), 1, SYSDATETIME(), SYSDATETIME()
FROM (SELECT TOP 3 id, sort_order FROM security_questions WHERE is_active = 1 ORDER BY sort_order) q;
""")

    student_answers = int(scalar(f"""
SELECT COUNT(*) FROM account_security_answers a
JOIN users u ON u.id = a.user_id
WHERE u.student_number = '{STUDENT_LOGIN}' AND a.account_type = 'User';
"""))
    org_answers = int(scalar(f"""
SELECT COUNT(*) FROM account_security_answers a
JOIN organizations o ON o.id = a.organization_id
WHERE o.organization_id = '{ORG_LOGIN}' AND a.account_type = 'Organization';
"""))
    check(student_answers == 3, f"Student fixture has 3 temporary answers (got {student_answers})")
    check(org_answers == 3, f"Organization fixture has 3 temporary answers (got {org_answers})")


def start_app():
    if health():
        if not START_APP:
            print(f"Using the already-running app at {BASE}.")
            return None
        raise RuntimeError(f"Something is already listening at {BASE}; set START_APP=0 or change BASE_URL.")

    build_dir = Path(tempfile.gettempdir()) / f"attendx-password-reset-build-{int(time.time())}"
    print("Building the web app for the smoke run...")
    build = subprocess.run(
        ["dotnet", "build", str(PROJECT), "--nologo", "--output", str(build_dir)],
        cwd=str(REPO), capture_output=True, text=True)
    if build.returncode != 0:
        raise RuntimeError("Build failed:\n" + build.stdout + "\n" + build.stderr)

    env = os.environ.copy()
    env["ASPNETCORE_ENVIRONMENT"] = "Development"
    env["ASPNETCORE_URLS"] = BASE
    log = open(APP_LOG, "w", encoding="utf-8")
    process = subprocess.Popen(
        ["dotnet", str(build_dir / "ASI.Basecode.WebApp.dll")],
        cwd=str(REPO / "ASI.Basecode.WebApp"),
        env=env, stdout=log, stderr=subprocess.STDOUT,
        creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if os.name == "nt" else 0)
    for _ in range(90):
        if health():
            print(f"App is ready at {BASE}.")
            return process
        if process.poll() is not None:
            break
        time.sleep(1)
    raise RuntimeError("App did not start. See " + str(APP_LOG))


def login(browser, user, password, expected_path):
    context = browser.new_context(
        viewport={"width": 1366, "height": 900})
    page = context.new_page()
    page.set_default_timeout(45000)
    page.goto(BASE + "/Account/Login")
    page.fill("#UserId", user)
    page.fill("#Password", password)
    page.click("#loginForm button[type=submit]")
    expect(page).to_have_url(re.compile(re.escape(expected_path)), timeout=30000)
    return context, page


def open_forgot(page):
    page.goto(BASE + "/Account/Login")
    page.get_by_role("link", name="Forgot password?").click()
    expect(page).to_have_url(re.compile(r"/Account/ForgotPassword$"))


def fill_answers(page, values):
    for index, value in enumerate(values):
        page.fill(f'input[name="Answers[{index}].Answer"]', value)


def reference_for_user(login_id):
    return scalar(f"""
SELECT TOP 1 r.reference_code
FROM password_reset_requests r
JOIN users u ON u.id = r.user_id
WHERE u.student_number = '{login_id}'
ORDER BY r.id DESC;
""")


def reference_for_org(org_id):
    return scalar(f"""
SELECT TOP 1 r.reference_code
FROM password_reset_requests r
JOIN organizations o ON o.id = r.organization_id
WHERE o.organization_id = '{org_id}'
ORDER BY r.id DESC;
""")


def approve_request(admin_page, marker):
    admin_page.goto(BASE + "/Admin/PasswordRequests")
    row = admin_page.locator("tr", has_text=marker)
    expect(row).to_be_visible(timeout=30000)
    expect(row).to_contain_text("Passed")
    row.get_by_role("button", name="Approve").click()
    expect(admin_page.locator(".ux-flash-ok")).to_contain_text("approved", timeout=30000)


def reject_request(admin_page, marker, reason):
    admin_page.goto(BASE + "/Admin/PasswordRequests")
    row = admin_page.locator("tr", has_text=marker)
    expect(row).to_be_visible(timeout=30000)
    row.locator('input[name="reason"]').fill(reason)
    row.get_by_role("button", name="Reject").click()
    expect(admin_page.locator(".ux-flash-ok")).to_contain_text("rejected", timeout=30000)


def run():
    app = None
    browser = None
    contexts = []
    try:
        app = start_app()
        setup_fixtures()

        with sync_playwright() as playwright:
            browser = playwright.chromium.launch(
                channel="chrome", headless=HEADLESS, slow_mo=SLOW_MO,
                args=["--start-maximized"])

            # ---------------------------------------------------------------- 1. student pending
            print("\n=== 1. Student temporary answers -> pending approval ===")
            student_context = browser.new_context(
                viewport={"width": 1366, "height": 900})
            contexts.append(student_context)
            student = student_context.new_page()
            student.set_default_timeout(45000)
            open_forgot(student)
            shot(student, "01_forgot_password.png")
            student.fill("#LoginId", STUDENT_LOGIN)
            student.fill("#Email", STUDENT_EMAIL)
            student.get_by_role("button", name="Continue").click()
            expect(student).to_have_url(re.compile(r"/Account/SecurityQuestions$"))
            shot(student, "02_security_questions.png")

            # One wrong answer must be rejected without locking the account.
            fill_answers(student, ["WRONG", "TEST", "TEST"])
            student.fill("#NewPassword", NEW_STUDENT_PASSWORD)
            student.fill("#ConfirmPassword", NEW_STUDENT_PASSWORD)
            student.get_by_role("button", name="Reset password").click()
            expect(student.locator(".account-message-error")).to_contain_text("incorrect", timeout=30000)
            check(True, "Wrong recovery answer is rejected")
            shot(student, "03_wrong_answer.png")

            # The page re-renders with blank answers; answer all three correctly now.
            fill_answers(student, ["TEST", "TEST", "TEST"])
            student.fill("#NewPassword", NEW_STUDENT_PASSWORD)
            student.fill("#ConfirmPassword", NEW_STUDENT_PASSWORD)
            student.get_by_role("button", name="Reset password").click()
            expect(student).to_have_url(re.compile(r"/Account/ResetPending"), timeout=30000)
            expect(student.get_by_text("Request submitted")).to_be_visible()
            student_ref = reference_for_user(STUDENT_LOGIN)
            check(bool(student_ref), f"Student pending request created: {student_ref}")
            shot(student, "04_student_pending.png")

            # ---------------------------------------------------------------- 2. status lookup
            print("\n=== 2. Status lookup while pending ===")
            student.goto(BASE + "/Account/ResetStatus")
            student.fill("#ReferenceCode", student_ref)
            student.fill("#LoginId", STUDENT_LOGIN)
            student.get_by_role("button", name="Check status").click()
            expect(student.get_by_text("Waiting for administrator approval")).to_be_visible(timeout=30000)
            check(True, "Status page shows the student request is pending")
            shot(student, "05_status_pending.png")

            # ---------------------------------------------------------------- 3. admin queue + approve
            print("\n=== 3. Admin approves the student request ===")
            admin_context, admin = login(browser, ADMIN_LOGIN, KNOWN_PASSWORD, "/Admin")
            contexts.append(admin_context)
            admin.on("dialog", lambda dialog: dialog.accept())
            admin.goto(BASE + "/Admin/PasswordRequests")
            shot(admin, "06_admin_queue.png")
            approve_request(admin, STUDENT_LOGIN)
            shot(admin, "07_admin_approved.png")
            check(True, "Admin approved the student request from the queue")

            # ---------------------------------------------------------------- 4. new password works
            print("\n=== 4. Student signs in with the new password ===")
            student_login_context, student_dashboard = login(
                browser, STUDENT_LOGIN, NEW_STUDENT_PASSWORD, "/Student")
            contexts.append(student_login_context)
            expect(student_dashboard.get_by_text("E2E Recovery").first).to_be_visible(timeout=30000)
            check(True, "Student signed in with the approved password")
            shot(student_dashboard, "08_student_dashboard.png")

            old_context = browser.new_context(viewport={"width": 1366, "height": 900})
            contexts.append(old_context)
            old_page = old_context.new_page()
            old_page.goto(BASE + "/Account/Login")
            old_page.fill("#UserId", STUDENT_LOGIN)
            old_page.fill("#Password", KNOWN_PASSWORD)
            old_page.click("#loginForm button[type=submit]")
            expect(old_page.locator(".account-message-error")).to_be_visible(timeout=30000)
            check("/Account/Login" in old_page.url, "The old student password no longer signs in")

            # ---------------------------------------------------------------- 5. profile recovery update
            print("\n=== 5. Student replaces temporary recovery questions ===")
            student_dashboard.goto(BASE + "/Profile/Index")
            expect(student_dashboard.get_by_text("Account recovery").first).to_be_visible()
            expect(student_dashboard.get_by_text("recovery answers are temporary", exact=False)).to_be_visible()
            shot(student_dashboard, "09_profile_recovery.png")
            for index, answer in enumerate(ANSWERS):
                student_dashboard.fill(
                    f'input[name="SecurityRecoveryForm.Answers[{index}].Answer"]', answer)
            student_dashboard.fill(
                'input[name="SecurityRecoveryForm.CurrentPassword"]', NEW_STUDENT_PASSWORD)
            student_dashboard.get_by_role("button", name="Save recovery questions").click()
            expect(student_dashboard.locator(".sx-notice-success, .ux-flash-ok, .sx-notice").first).to_be_visible(
                timeout=30000)
            real_answers = int(scalar(f"""
SELECT COUNT(*) FROM account_security_answers a
JOIN users u ON u.id = a.user_id
WHERE u.student_number = '{STUDENT_LOGIN}' AND a.is_temporary = 0;
"""))
            check(real_answers == 3, f"Profile stored 3 real recovery answers (got {real_answers})")
            shot(student_dashboard, "10_profile_recovery_saved.png")

            # ---------------------------------------------------------------- 6. instant student reset
            print("\n=== 6. Student with real answers resets immediately ===")
            instant_context = browser.new_context(
                viewport={"width": 1366, "height": 900})
            contexts.append(instant_context)
            instant = instant_context.new_page()
            instant.set_default_timeout(45000)
            open_forgot(instant)
            instant.fill("#LoginId", STUDENT_LOGIN)
            instant.fill("#Email", STUDENT_EMAIL)
            instant.get_by_role("button", name="Continue").click()
            expect(instant).to_have_url(re.compile(r"/Account/SecurityQuestions$"))
            fill_answers(instant, ANSWERS)
            instant.fill("#NewPassword", NEW_STUDENT_PASSWORD_2)
            instant.fill("#ConfirmPassword", NEW_STUDENT_PASSWORD_2)
            instant.get_by_role("button", name="Reset password").click()
            expect(instant).to_have_url(re.compile(r"/Account/ResetComplete"), timeout=30000)
            expect(instant.get_by_text("Password changed")).to_be_visible()
            check(True, "Student with real answers was reset immediately (no admin queue)")
            shot(instant, "11_instant_reset.png")

            instant_login_context, instant_dashboard = login(
                browser, STUDENT_LOGIN, NEW_STUDENT_PASSWORD_2, "/Student")
            contexts.append(instant_login_context)
            check(True, "Student signed in with the instantly reset password")

            # ---------------------------------------------------------------- 7. organization approval
            print("\n=== 7. Organization answers TEST -> admin approval ===")
            org_context = browser.new_context(
                viewport={"width": 1366, "height": 900})
            contexts.append(org_context)
            org = org_context.new_page()
            org.set_default_timeout(45000)
            open_forgot(org)
            org.fill("#LoginId", ORG_LOGIN)
            org.fill("#Email", ORG_EMAIL)
            org.get_by_role("button", name="Continue").click()
            expect(org).to_have_url(re.compile(r"/Account/SecurityQuestions$"))
            fill_answers(org, ["TEST", "TEST", "TEST"])
            org.fill("#NewPassword", NEW_ORG_PASSWORD)
            org.fill("#ConfirmPassword", NEW_ORG_PASSWORD)
            org.get_by_role("button", name="Reset password").click()
            expect(org).to_have_url(re.compile(r"/Account/ResetPending"), timeout=30000)
            org_ref = reference_for_org(ORG_LOGIN)
            check(bool(org_ref), f"Organization pending request created: {org_ref}")
            shot(org, "12_org_pending.png")

            approve_request(admin, ORG_LOGIN)
            check(True, "Admin approved the organization request")
            org_login_context, org_dashboard = login(
                browser, ORG_LOGIN, NEW_ORG_PASSWORD, "/Organizer")
            contexts.append(org_login_context)
            expect(org_dashboard.get_by_text("E2E Recovery Organization").first).to_be_visible(timeout=30000)
            check(True, "Organization signed in with the approved password")
            shot(org_dashboard, "13_org_dashboard.png")

            # ---------------------------------------------------------------- 8. fallback + reject
            print("\n=== 8. Fallback request -> admin rejects -> status shows reason ===")
            fallback_context = browser.new_context(
                viewport={"width": 1366, "height": 900})
            contexts.append(fallback_context)
            fallback = fallback_context.new_page()
            fallback.set_default_timeout(45000)
            open_forgot(fallback)
            fallback.fill("#LoginId", NO_QUESTIONS_LOGIN)
            fallback.fill("#Email", NO_QUESTIONS_EMAIL)
            fallback.get_by_role("button", name="Continue").click()
            expect(fallback.get_by_text("Request administrator help")).to_be_visible(timeout=30000)
            fallback.fill("#FallbackNewPassword", NEW_NOQ_PASSWORD)
            fallback.fill("#FallbackConfirmPassword", NEW_NOQ_PASSWORD)
            fallback.fill("#FallbackNote", "I lost access to my recovery email.")
            fallback.get_by_role("button", name="Submit admin request").click()
            expect(fallback).to_have_url(re.compile(r"/Account/ResetPending"), timeout=30000)
            noq_ref = reference_for_user(NO_QUESTIONS_LOGIN)
            check(bool(noq_ref), f"Fallback request created: {noq_ref}")

            reject_request(admin, NO_QUESTIONS_LOGIN, "Identity could not be verified")
            check(True, "Admin rejected the fallback request with a reason")

            fallback.goto(BASE + "/Account/ResetStatus")
            fallback.fill("#ReferenceCode", noq_ref)
            fallback.fill("#LoginId", NO_QUESTIONS_LOGIN)
            fallback.get_by_role("button", name="Check status").click()
            expect(fallback.get_by_text("rejected", exact=False).first).to_be_visible(timeout=30000)
            expect(fallback.get_by_text("Identity could not be verified").first).to_be_visible()
            check(True, "Status page shows the rejection and its reason")
            shot(fallback, "14_fallback_rejected.png")

            # ---------------------------------------------------------------- 9. registration
            print("\n=== 9. New student registration stores real recovery answers ===")
            reg_context = browser.new_context(
                viewport={"width": 1366, "height": 900})
            contexts.append(reg_context)
            reg = reg_context.new_page()
            reg.set_default_timeout(45000)
            reg.goto(BASE + "/Account/Register")
            reg.fill("#FirstName", "E2E")
            reg.fill("#LastName", "Registration")
            reg.fill("#StudentIdNumber", REG_LOGIN)
            reg.fill("#Email", REG_EMAIL)
            reg.select_option("#Program", index=1)
            reg.fill("#Password", NEW_REG_PASSWORD)
            reg.fill("#ConfirmPassword", NEW_REG_PASSWORD)
            for index, answer in enumerate(ANSWERS):
                reg.select_option(f"#SecurityAnswers_{index}__QuestionId", index=index + 1)
                reg.fill(f'input[name="SecurityAnswers[{index}].Answer"]', answer)
            shot(reg, "15_registration_form.png")
            reg.get_by_role("button", name="Create Student Account").click()
            expect(reg).to_have_url(re.compile(r"/Account/Login"), timeout=30000)
            expect(reg.get_by_text("Student registration submitted")).to_be_visible()
            reg_answers = int(scalar(f"""
SELECT COUNT(*) FROM account_security_answers a
JOIN users u ON u.id = a.user_id
WHERE u.student_number = '{REG_LOGIN}' AND a.is_temporary = 0;
"""))
            check(reg_answers == 3, f"Registration stored 3 real recovery answers (got {reg_answers})")
            shot(reg, "16_registration_success.png")

            # ---------------------------------------------------------------- summary
            passed = sum(1 for ok, _ in RESULTS if ok)
            failed = len(RESULTS) - passed
            print("\n=== SMOKE SUMMARY ===")
            for ok, message in RESULTS:
                print(("PASS" if ok else "FAIL") + ": " + message)
            print(f"RESULT: {passed} passed, {failed} failed")
            print(f"Screenshots: {ART}")
            return 0 if failed == 0 else 1
    finally:
        for context in contexts:
            try:
                context.close()
            except Exception:
                pass
        if browser is not None:
            try:
                browser.close()
            except Exception:
                pass
        if not KEEP_FIXTURES:
            try:
                cleanup_fixtures()
                print("Temporary fixtures removed.")
            except Exception as error:
                print(f"Fixture cleanup failed: {error}")
        if app is not None:
            try:
                app.terminate()
                app.wait(timeout=15)
            except Exception:
                try:
                    app.kill()
                except Exception:
                    pass
            print("Temporary app stopped.")


if __name__ == "__main__":
    try:
        sys.exit(run())
    except Exception as error:
        print(f"\nSMOKE EXCEPTION: {error}")
        print(f"App log: {APP_LOG}")
        raise
