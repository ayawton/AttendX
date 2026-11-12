#!/usr/bin/env python3
"""Headless or headed smoke check for the public AttendX landing page.

Checks the root route, navigation, CTAs, image loading, responsive overflow, mobile menu,
and reduced-motion behavior. It does not touch the database.
"""

import os
import subprocess
import sys
import tempfile
import time
import urllib.request
from pathlib import Path

from playwright.sync_api import sync_playwright

REPO = Path(__file__).resolve().parents[2]
BASE = os.environ.get("BASE_URL", "http://127.0.0.1:5199").rstrip("/")
HEADLESS = os.environ.get("HEADLESS", "1") == "1"
ART = Path(tempfile.gettempdir()) / "attendx-landing-check"
ART.mkdir(parents=True, exist_ok=True)
LOG = ART / "app.log"


def health():
    try:
        with urllib.request.urlopen(BASE + "/", timeout=2) as response:
            return response.status == 200
    except Exception:
        return False


def start_app():
    if health():
        return None, None
    env = os.environ.copy()
    env["ASPNETCORE_URLS"] = BASE
    log = open(LOG, "w", encoding="utf-8")
    process = subprocess.Popen(
        ["dotnet", "run", "--project", str(REPO / "ASI.Basecode.WebApp" / "ASI.Basecode.WebApp.csproj"),
         "--no-build", "--no-launch-profile"],
        cwd=str(REPO), env=env, stdout=log, stderr=subprocess.STDOUT,
        creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if os.name == "nt" else 0)
    for _ in range(70):
        if health():
            return process, log
        time.sleep(1)
    raise RuntimeError("App did not start")


def check(condition, message):
    print(("PASS: " if condition else "FAIL: ") + message)
    if not condition:
        raise AssertionError(message)


def main():
    app = None
    log = None
    try:
        app, log = start_app()
        with sync_playwright() as playwright:
            browser = playwright.chromium.launch(channel="chrome", headless=HEADLESS)

            desktop = browser.new_page(viewport={"width": 1440, "height": 1000}, device_scale_factor=1)
            response = desktop.goto(BASE + "/", wait_until="networkidle")
            desktop.evaluate("document.querySelectorAll('[data-reveal]').forEach(el => el.classList.add('is-visible'))")
            check(response.status == 200, "root route responds with 200")
            check("Every headcount" in desktop.locator("h1").inner_text(), "hero headline is present")
            check(desktop.locator('a[href="#product"]').count() >= 1, "product anchor is present")
            check(desktop.locator('a[href="#faq"]').count() >= 1, "FAQ anchor is present")
            sign_in_href = desktop.locator(".lp-nav-signin").first.get_attribute("href")
            primary_href = desktop.locator(".lp-nav-actions .lp-btn-primary").get_attribute("href")
            check(sign_in_href and "/Account/Login" in sign_in_href, f"sign-in CTA points to login ({sign_in_href})")
            check(primary_href and "/Account/Register" in primary_href, f"primary CTA points to registration ({primary_href})")

            desktop.evaluate("window.scrollTo(0, document.body.scrollHeight)")
            desktop.wait_for_timeout(700)
            broken = desktop.evaluate("Array.from(document.images).filter(i => !i.complete || i.naturalWidth === 0).map(i => i.src)")
            check(not broken, f"all images load ({len(broken)} broken)")
            desktop.evaluate("window.scrollTo(0, 0)")
            desktop.wait_for_timeout(150)
            desktop.screenshot(path=str(ART / "landing-desktop.png"), full_page=True)

            for width, height, label in [(1024, 900, "1024"), (768, 900, "768"), (390, 844, "390")]:
                page = browser.new_page(viewport={"width": width, "height": height}, device_scale_factor=1)
                page.goto(BASE + "/", wait_until="networkidle")
                overflow = page.evaluate("document.documentElement.scrollWidth - window.innerWidth")
                check(overflow <= 0, f"no horizontal overflow at {label}px (overflow {overflow})")
                page.evaluate("window.scrollTo(0, document.body.scrollHeight)")
                page.wait_for_timeout(500)
                page.evaluate("document.querySelectorAll('[data-reveal]').forEach(el => el.classList.add('is-visible'))")
                page.evaluate("window.scrollTo(0, 0)")
                page.wait_for_timeout(100)
                page.screenshot(path=str(ART / f"landing-{label}.png"), full_page=True)
                if label == "390":
                    toggle = page.locator(".lp-nav-toggle")
                    check(toggle.is_visible(), "mobile menu button is visible")
                    toggle.click()
                    page.wait_for_timeout(350)
                    check(toggle.get_attribute("aria-expanded") == "true", "mobile menu opens")
                    check(page.locator(".lp-nav-links.is-open").count() == 1, "mobile menu panel is open")
                    toggle.click()
                    page.wait_for_timeout(350)
                    check(toggle.get_attribute("aria-expanded") == "false", "mobile menu closes")
                    page.screenshot(path=str(ART / "landing-mobile-menu-closed.png"))

            reduced = browser.new_context(viewport={"width": 1440, "height": 1000}, reduced_motion="reduce").new_page()
            reduced.goto(BASE + "/", wait_until="networkidle")
            check(reduced.evaluate("getComputedStyle(document.querySelector('[data-reveal]')).opacity") == "1",
                  "reduced motion shows content immediately")
            check(reduced.evaluate("document.documentElement.classList.contains('lp-reveal-ready')") is False,
                  "reduced motion skips reveal preparation")

            register = browser.new_page(viewport={"width": 1440, "height": 1000})
            register.goto(BASE + "/Account/Register", wait_until="domcontentloaded")
            back_href = register.locator(".reg-back-link").get_attribute("href")
            check(back_href and "/Account/Login" in back_href, f"registration back-link points to login ({back_href})")

            signed_in = browser.new_page(viewport={"width": 1440, "height": 1000})
            signed_in.goto(BASE + "/Account/Login", wait_until="domcontentloaded")
            signed_in.fill("#UserId", "18972141")
            signed_in.fill("#Password", "Al-4223680!")
            signed_in.click("#loginForm button[type=submit]")
            signed_in.wait_for_url(lambda url: "/Account/Login" not in url)
            signed_in.goto(BASE + "/", wait_until="networkidle")
            check(signed_in.locator(".lp-nav-actions .lp-btn-primary").inner_text().strip() == "Open workspace",
                  "signed-in nav offers the workspace")
            check(signed_in.locator(".lp-nav-signin").first.inner_text().strip() == "Browse events",
                  "signed-in nav offers event browsing")

            browser.close()
        print(f"Landing check passed. Screenshots: {ART}")
        return 0
    except Exception as error:
        print(f"LANDING CHECK FAILED: {type(error).__name__}: {error}")
        if log:
            print("\n".join(LOG.read_text(encoding="utf-8", errors="replace").splitlines()[-30:]))
        return 1
    finally:
        if app and app.poll() is None:
            subprocess.run(["taskkill", "/PID", str(app.pid), "/T", "/F"], capture_output=True)
        if log:
            log.close()


if __name__ == "__main__":
    sys.exit(main())
