# QR Check-In — Mobile Hotspot Demo Setup

This guide sets up AttendX so a phone and the computer running the app can use QR check-in over a
mobile hotspot or the same Wi-Fi network.

The short version:

- Same hotspot/Wi-Fi is usually enough for the devices to talk, but **"both have internet" is not the
  same as "both are on the same network."**
- The computer running AttendX is the **server**. The phone only needs to reach that computer.
- The app works over a local hotspot **without internet**, but **camera scanning needs HTTPS or
  `localhost`**. Plain `http://192.168.x.x` allows login and manual code entry, but mobile browsers
  block the camera.
- No offline queue exists. The phone must be able to reach the app when submitting a check-in.

---

## 1. What works and what does not

| Setup | App loads | Camera scan | Manual code entry | Internet needed |
|---|---|---|---|---|
| Phone and laptop on the same hotspot/Wi-Fi, app bound to LAN | Yes | Only over HTTPS | Yes | No |
| Phone and laptop on the same hotspot/Wi-Fi, app over plain HTTP | Yes | **No** — camera is blocked | Yes | No |
| Phone on mobile data, laptop on Wi-Fi | No (private IP is unreachable) | No | No | — |
| App hosted publicly, or exposed through an HTTPS tunnel | Yes | Yes | Yes | Yes |

The app itself does not call any external QR service. `qrcode.js` draws the QR and `jsQR` reads it
locally. The scanned value is sent to the AttendX server, which validates the event, registration,
code, and duplicate attendance before writing the record.

---

## 2. Prerequisites

- The app is built and can run on the laptop.
- The laptop has the `attendx_db` database.
- Both devices are connected to the **same hotspot or Wi-Fi**.
- You know the laptop's local IPv4 address.
- You have the test accounts from the [QR Check-In testing checklist](qr-checkin-testing-checklist.md).

> If the hotspot has "client isolation" or "AP isolation" enabled, the phone may not be able to reach
> the laptop even though both are connected. Disable it or use a normal Wi-Fi router.

---

## 3. Find the laptop's local IP

On Windows:

```powershell
ipconfig
```

Use the IPv4 address of the adapter connected to the hotspot/Wi-Fi. Common hotspot addresses look like:

- `192.168.43.x` when an Android phone is the hotspot
- `192.168.137.1` when Windows Mobile Hotspot is used
- `192.168.1.x` or `10.0.0.x` on a normal router

Example: `192.168.43.25`.

From the phone's browser, open:

```
http://<laptop-ip>:5199/Account/Login
```

If that page does not load, fix networking before trying QR flows.

---

## 4. Start the app on the LAN interface

The default Visual Studio launch profile binds only to `localhost`, which the phone cannot reach. Bind
the app to all interfaces for direct hotspot access.

From the repository root:

```powershell
$env:ASPNETCORE_URLS = "http://0.0.0.0:5199"
dotnet run --project ASI.Basecode.WebApp
```

When finished, clear the environment variable:

```powershell
Remove-Item Env:ASPNETCORE_URLS
```

Alternative: change the `applicationUrl` in
`ASI.Basecode.WebApp/Properties/launchSettings.json` to use `0.0.0.0` instead of `localhost`.

> If you use an HTTPS tunnel (section 6), you do **not** need `0.0.0.0`; the tunnel can connect to
> `localhost` on the same laptop.

---

## 5. Allow the port through Windows Firewall

The first time the app listens on a LAN port, Windows may show a firewall prompt. Allow access on
**Private networks**.

If there is no prompt and the phone still cannot connect, run PowerShell **as Administrator**:

```powershell
New-NetFirewallRule `
  -DisplayName "AttendX QR Demo" `
  -Direction Inbound `
  -Protocol TCP `
  -LocalPort 5199 `
  -Action Allow
```

To remove the rule after the demo:

```powershell
Remove-NetFirewallRule -DisplayName "AttendX QR Demo"
```

Also make sure the network profile is **Private**, not Public, if Windows is blocking discovery or
inbound connections.

---

## 6. Make the camera work: HTTPS options

Mobile Chrome and Safari require a secure context for `getUserMedia`. `localhost` is secure, but
`http://192.168.x.x` is not.

### Option A — HTTPS tunnel (easiest for a demo)

Run the app on HTTP, then expose it through a tunnel:

```powershell
$env:ASPNETCORE_URLS = "http://localhost:5199"
dotnet run --project ASI.Basecode.WebApp
```

In a second terminal:

```powershell
cloudflared tunnel --url http://localhost:5199
```

Open the generated `https://...` URL on the phone. The tunnel provides HTTPS, so the camera is
allowed. This option requires internet access on the laptop running the tunnel.

If you tunnel the app's existing HTTPS endpoint instead and get a certificate error, use:

```powershell
cloudflared tunnel --url https://localhost:62219 --no-tls-verify
```

### Option B — Trusted certificate for the LAN IP (advanced)

Use HTTPS bound to the laptop's LAN IP and install the issuing certificate on the phone. The
certificate must include the LAN IP in its subject alternative names. Plain self-signed certificates
usually cause a browser warning, and an untrusted certificate can still block camera access.

### Option C — Manual code entry (no HTTPS needed)

The scan pages include a text input:

- Student self check-in: enter the event code (`EVT-…`).
- Organizer pass check-in: enter the student's pass code (`AXP-…`).

This works over plain HTTP on the hotspot, but you lose the camera convenience.

---

## 7. Run the demo flow

1. Start the app and confirm the login page loads on the phone.
2. Sign in to the organizer workspace on the laptop:
   - `ORG-BSCS-1004` / `Al-4223680!`
3. Open or create an event whose time window includes **now**, and set its status to `Ongoing`.
4. Open **Display event QR** on the laptop/projector. The students scan this shared event code.
5. On the student's phone:
   - Sign in as a student with a confirmed registration.
   - Open **My registrations → View pass** to see the individual `AXP-…` QR.
   - Open the event's **Scan event QR** page to self check in, or let the organizer scan the individual
     pass.
6. Verify the result:
   - The scan page shows the attendance status and check-in time.
   - Organizer → **Participants** shows the student, `Present` or `Late`, method (`Event_QR` or
     `Individual_QR`), and the timestamp.
   - A repeated scan is rejected as already checked in.
7. If the camera is blocked, use the manual code field with the same code.

---

## 8. Troubleshooting

| Symptom | Check |
|---|---|
| Phone cannot open the login page | Correct laptop IPv4? Same hotspot? Firewall rule? App bound to `0.0.0.0`? Network profile set to Private? Hotspot client isolation disabled? |
| Page opens but camera button says blocked | You are on `http://192.168.x.x`. Use an HTTPS tunnel, a trusted LAN certificate, or manual code entry. |
| Login fails | Use the seeded accounts from the testing checklist; the organizer account uses an `ORG-` ID, students use student numbers. |
| "Check-in opens when the event starts" | Set the event status to `Ongoing` and ensure the current time is inside the start/end window. |
| "You need a confirmed registration" | The student is not registered or the registration is `Waitlisted`/`Cancelled`. |
| "This pass is not recognised" / wrong event | The pass belongs to another event or was regenerated. Use the current pass from the student's Pass page. |
| "Already checked in" | Duplicate prevention is working: there is already an attendance row for that registration. |
| Check-in page loads but submit fails | The phone cannot reach the server, or the event/registration changed. Check the laptop app is running and the phone is still on the hotspot. |
| Camera works on localhost but not on the phone | `localhost` on the phone is the phone itself. Use the laptop's LAN IP or an HTTPS tunnel. |
| Tunnel URL fails | The laptop needs internet for the tunnel. If the hotspot has no data, use direct HTTP plus manual code entry. |

---

## 9. Security notes

- This is a development/demo setup. Do not expose the dev server publicly without considering the
  authentication and transport security implications.
- A tunnel URL is publicly reachable even though the app still requires authentication. Stop the
  tunnel after the demo.
- Stop the app and remove the firewall rule when finished.
- Event QR codes can be rotated from the Event QR page; the previous code stops working immediately.
- Individual passes are bearer tokens. Do not share a pass; a copied pass can be scanned.

---

## 10. Quick command summary

```powershell
# 1. Find the laptop IP
ipconfig

# 2. Bind the app to all interfaces for direct phone access
$env:ASPNETCORE_URLS = "http://0.0.0.0:5199"
dotnet run --project ASI.Basecode.WebApp

# 3. If the camera must work, expose HTTPS through a tunnel
#    (in a second terminal; requires internet)
cloudflared tunnel --url http://localhost:5199

# 4. On the phone, open either:
#    http://<laptop-ip>:5199/Account/Login
#    or the generated https://... tunnel URL
```

If you only need to demonstrate check-in and the camera is blocked, stay on the hotspot and use the
manual code fields; the server-side validation and attendance behavior are the same.
