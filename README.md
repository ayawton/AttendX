# C# BaseCode
## _ASI Bridge/JumpStart Program BaseCode_

This is the base code that will be used during the bridge and jumpstart program.
```
```
## Installation
1.  Open the `.sln` file.
    _※Use Visual Studio 2022_
2.  Change connection strings on the `appsettings.json` base on your server
3.  Set `ASI.Basecode.WebApp` as the Startup project.
4.  Clean and ReBuild the solution.

## Landing Page

The public landing page is served at `/` and documented in [docs/landing-page.md](docs/landing-page.md).
It uses self-hosted Geist fonts and local CSS/JS only; no external font or animation CDNs.

## Code Structure

- `ASI.Basecode.Data`
    - This project contains the repositories and other logics that involves with database.
    - Make sure that the repository is for db processing only.
    - If it involves additional logic, move the logic into the service file.
- `ASI.Basecode.Resources`
    - This project is dedicated to storing messages, labels, and other resources used by the website.
    - It serves as a centralized location for managing static content that is displayed to users.
    - Store all messages, labels, translations, and any non-code assets required for the site in this project.
- `ASI.Basecode.Services`
    - This project contains the services and other processing logics before connecting to the repository.
    - This can also contains classes that can be use by the WebApp project with/without db processing.
- `ASI.Basecode.WebApp`
    - This project contains the main codes especially the `Controllers` and `Views`.
    - This is where you put the connection logic to the APIs.
    - Make sure that the controllers are clean and no other logic should involve.
    - If it involves additional logic, move the logic into the service file.
```
```

## Audit & Security

The audit trail, attendance modification log, permission rules, validation, and retention policy are
documented in [docs/audit-security.md](docs/audit-security.md).

## Individual Pass Check-In

The attendance system is documented in [docs/qr-checkin.md](docs/qr-checkin.md): student individual passes, organizer pass scanning, manual attendance, validation rules, and the phone demo setup. Students do not scan a shared event QR; only event staff scan passes.

For manual QA, use the [QR Check-In testing checklist](docs/qr-checkin-testing-checklist.md). It includes test data setup, expected results for every flow, and the current known gaps.

For a live headed browser pass, run `python tools/e2e/attendx_qr_live_e2e.py`. It drives Chrome through the QR and attendance flows, verifies the database, and cleans up its temporary fixtures. See [tools/e2e/README.md](tools/e2e/README.md).
