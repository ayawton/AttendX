# Landing page

The public AttendX landing page is served at `/` and is the entry point for people who are not
signed in. Sign-in, student registration, and organization registration remain on their existing
`/Account/...` routes.

## Design direction

**Trust-first editorial, built on the existing AttendX language.** The page keeps the product's teal
accent (`#0F766E`), mint tints, and off-white paper background, then gives them more air, a stronger
type scale, and real product screenshots.

- **Theme:** one light theme for the whole page, with a single deep-ink final CTA band as the closing
  composition.
- **Type:** self-hosted **Geist** variable sans and **Geist Mono** for small labels and codes. No
  Google Fonts or external font CDN.
- **Navigation:** floating pill nav that detaches from the top edge and gains a more solid surface
  after the hero. Mobile uses a full-width dropdown with an animated close control.
- **Motion:** restrained. Entry reveals use `IntersectionObserver`; buttons use a short press/hover
  transition. No scroll hijacking, marquees, or infinite loops.
- **Radius and surfaces:** one 22px card radius, pill buttons, tinted soft shadows, and a small set of
  hairlines. No default Bootstrap cards.
- **Images:** real screenshots captured from the running app, not fake div-based screenshots.

## Page sections

1. Floating navigation
2. Split hero with a real workspace screenshot
3. Role strip for students, organization officers, and event staff
4. Recent-check-ins preview, explicitly labelled as a product preview
5. Five-cell product bento: event QR, individual pass, dashboard view, manual corrections, record
6. Three-step “how it works”
7. Full-width participant-management screenshot
8. Event QR and individual-pass cards
9. Role breakdown
10. FAQ
11. Final CTA and footer

## Files

| File | Purpose |
|---|---|
| `ASI.Basecode.WebApp/Views/Home/Landing.cshtml` | Page content and section structure |
| `ASI.Basecode.WebApp/Views/Shared/_LandingLayout.cshtml` | Standalone layout with local fonts and CSS |
| `ASI.Basecode.WebApp/wwwroot/css/landing.css` | Design tokens, layout, components, responsive rules, reveal motion |
| `ASI.Basecode.WebApp/wwwroot/js/landing.js` | Reveal observer, nav scroll state, mobile menu |
| `ASI.Basecode.WebApp/wwwroot/fonts/geist/` | Self-hosted Geist and Geist Mono plus the OFL license |
| `ASI.Basecode.WebApp/wwwroot/img/landing/` | Real product screenshots used by the page |
| `tools/e2e/capture_landing_screenshots.py` | Rebuilds the landing screenshots from a temporary event |
| `tools/e2e/check_landing.py` | Responsive, CTA, image, navigation, and reduced-motion check |

`Program.cs` adds a root route to `Home/Landing`. `HomeController.Landing` is `[AllowAnonymous]`, so
the page is public even though the rest of the app uses the global authorization filter. An explicit
`Account/Login` route is registered before the landing route so existing tag-helper links and
`Url.Action("Login", "Account")` calls keep generating `/Account/Login` instead of `/`.

## Rebuilding the screenshots

The capture script creates a temporary event with a mix of confirmed, registered, and waitlisted
registrations, plus Present/Late/Excused/Absent attendance. It signs in as the seeded organizer and
student, saves four images, and removes the fixtures.

From the repository root:

```powershell
python tools/e2e/capture_landing_screenshots.py
```

It writes:

```
ASI.Basecode.WebApp/wwwroot/img/landing/hero-workspace.png
ASI.Basecode.WebApp/wwwroot/img/landing/participants.png
ASI.Basecode.WebApp/wwwroot/img/landing/event-qr-card.png
ASI.Basecode.WebApp/wwwroot/img/landing/student-pass-card.png
```

Requirements: Python Playwright, installed Chrome (`channel="chrome"`), `sqlcmd`, and the local
`attendx_db` with the seeded organization and student accounts.

## Running the landing-page check

```powershell
python tools/e2e/check_landing.py
```

The script starts the app if needed, then verifies:

- `/` returns 200 and shows the hero
- navigation anchors exist
- sign-in and registration CTAs point to the correct routes
- the registration page's back-to-login link still resolves to `/Account/Login`
- all images load
- no horizontal overflow at 1024, 768, and 390 px
- the mobile menu opens and closes
- reduced motion shows content immediately

Screenshots are written to `%TEMP%\attendx-landing-check\`.

## Responsive behavior

- Desktop: two-column hero; 7/5 bento row followed by a 4/4/4 row.
- Tablet: single-column hero; the bento contracts to two columns; the audit cell becomes full width.
- Mobile: floating nav becomes a menu button; hero copy and the product preview stack; the bento,
  roles, and footer become single-column.

The page uses `clamp()` for display type, `min-height` with `100dvh` rather than fixed viewport
height, and keeps all interactive targets at a comfortable touch size.

## Editing content

- Change section copy directly in `Landing.cshtml`.
- Keep the hero to one short headline and one short sub-paragraph; the current layout is tuned for a
  two-line headline at desktop.
- Reuse the existing `lp-btn`, `lp-status`, and `lp-eyebrow` classes rather than adding new button or
  badge styles.
- Keep one accent color. The page intentionally does not introduce a second brand hue.
- If you add a new image, capture it from the real app rather than building a fake screenshot in HTML.
- After changing the layout, run `check_landing.py` and inspect the generated screenshots at 1440,
  1024, 768, and 390 px.

## Accessibility and performance

- Self-hosted fonts with `font-display: swap`; preload the two variable fonts.
- Reduced motion disables reveal transitions and leaves all content visible.
- The mobile menu exposes `aria-expanded` and `aria-controls` and closes on Escape or link selection.
- Images have alt text and width/height attributes to limit layout shift.
- No external CSS or JavaScript CDNs are used by the landing layout.
