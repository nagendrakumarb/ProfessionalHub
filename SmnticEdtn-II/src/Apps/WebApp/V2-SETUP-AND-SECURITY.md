# Professional Hub V2 – setup and implementation notes

## What is implemented

- Resume Tools remain anonymous; the home page and applied-jobs area are not protected by authentication.
- The Examination route (`/exams`) requires a personal Microsoft or Google browser identity.
- Microsoft sign-in uses OpenID Connect authorization-code flow with PKCE through `oidc-client-ts`. Google sign-in uses Google Identity Services browser credentials; the app verifies the returned signed identity credential in the browser for local profile identity.
- Microsoft uses the `consumers` authority, which is intended for personal Microsoft accounts. A Gmail address can be used if that address is registered as a Microsoft account.
- Examination records continue to use the existing browser IndexedDB database. The app encrypts exam files, attempts and settings transparently with AES-GCM and a non-exportable browser-held key. Existing version-1 records are migrated to encrypted records when read.
- Candidate profile details and exam records are stored locally.
- Passed attempts create a printable personal achievement certificate, which is stored with the candidate records and included in profile export/import.
- Export creates a password-encrypted `.phprofile` file using AES-256-GCM and PBKDF2-SHA-256 for exam records. Configuration also creates a password-encrypted `.phbackup` file containing search/resume preferences, provider keys, applied-job records, and tailored resumes.
- Existing exam `.oef` import, exam runner, grading, attempt history and Resume Tools code are retained.

## Required identity-provider configuration

The repository intentionally contains empty client IDs. Do not commit credentials or client secrets.

### Microsoft Personal Account

1. Create an app registration in Microsoft Entra app registrations.
2. Select the account type that supports **personal Microsoft accounts**.
3. Add a **Single-page application (SPA)** redirect URI:
   `https://professionalhub.co.in/auth/callback/microsoft`
4. Add the localhost callback URI used by your local development profile if needed.
5. In Windows Creator → File → Publish to GitHub, enter the Application (client) ID in the Microsoft personal-account field and choose **Publish sign-in setup**. The Creator updates the site's shared public sign-in configuration in the selected repository.
6. The Creator applies the personal-account-only authority `https://login.microsoftonline.com/consumers/v2.0`.

This provider accepts personal Microsoft accounts, not only Outlook/Hotmail addresses. A Gmail address must first be registered as a Microsoft account to use this button.

### Google

1. Create an OAuth client in Google Cloud Console and configure the OAuth consent screen.
2. Add the site origin `https://professionalhub.co.in`.
3. Add `https://professionalhub.co.in` as an authorized JavaScript origin. Google Identity Services returns its credential directly to the browser, so no Google redirect URI is needed.
4. Add the localhost JavaScript origin for local development if needed.
5. In Windows Creator → File → Publish to GitHub, enter the OAuth web client ID in the Google field and choose **Publish sign-in setup**.
6. The Creator applies the Google authority `https://accounts.google.com`.

The app is static and has no trusted server-side session or account database. The client IDs are public identifiers, not secrets. The OIDC client library and Google Identity Services library are loaded from their providers when sign-in is used, so identity sign-in requires an internet connection. Google sign-in only identifies the browser profile for local features; it does not authorize access to server resources.

## Profile file

- File extension: `.phprofile`
- File format: versioned JSON envelope
- Encryption: AES-256-GCM
- Password key derivation: PBKDF2-HMAC-SHA-256, 310,000 iterations, random 128-bit salt
- Random 96-bit GCM IV per export
- Minimum export password length: 12 characters
- Maximum import file size: 64 MiB
- Import merges by record ID/key; matching local records are replaced by the imported record.

The password is not saved. Losing it means the encrypted export cannot be restored. Keep the file and password separately.

## Storage and trust boundaries

- Exam records and the generated browser encryption key are held in browser-managed IndexedDB. Provider keys and applied-job records are encrypted into the mapped folder. Search roles and locations are written as readable non-sensitive text in that folder and mirrored in browser storage; a folder under OneDrive can sync these preferences.
- Browser-held encryption keys protect records at rest against casual inspection. They are not a security boundary against malicious same-origin JavaScript, browser-profile compromise, or a user controlling their own browser.
- Browser data can be cleared or evicted. Keep current `.phprofile` and `.phbackup` files and store each password separately.
- The `.phbackup` passphrase derives a portable AES-GCM key with PBKDF2-SHA-256; it is requested by the user and is never stored. Restoring re-encrypts provider keys and applied-job data for the destination browser profile.
- Sign-in establishes an identity for the client-side experience; it does not create a trusted server session or central account database.
- Because exam grading and records are handled in the browser, a determined user can modify local code or data. These records must not be represented as tamper-proof official certification results.
- Secure server-enforced administrator roles, centrally managed exam publishing, and independently verifiable official certificates require a trusted backend or external verification authority. They are deliberately not simulated with a client-side email allow-list.

## Build verification

The editing environment used to prepare this package did not include the .NET SDK. JavaScript module syntax and the appsettings JSON were checked, but a `dotnet build` and browser-based identity-provider round trip still need to be run in a .NET 10 environment after the two provider client IDs and redirect URIs are configured.

## Centralized application configuration screen

The WebApp is a static Blazor WebAssembly application. Its OAuth client IDs are public identifiers supplied by the owner through Windows Creator and shared by all candidates. Client secrets must never be shipped to the browser. The Configuration screen is for candidate-owned choices and local records, not site administration.

## Configuration page (tabbed)

`/configuration` provides candidate-facing settings:

1. **Job Providers & API Keys** – keyless sources (Remote OK, Remotive, We Work Remotely) are active by default; credential-based providers (TheirStack, SerpApi, Apify, RapidAPI, Parse.bot) take a key and are saved **encrypted** to the mapped folder (`<folder>/config/job-providers.phcfg`).
2. **Search Options & Job Data** – starts with the published role and location defaults and lets each candidate add options in a grid or paste/import plain text. Personal choices are stored in the mapped folder as readable text and mirrored in browser storage when a folder is mapped; otherwise they stay in that browser.
3. **Local Folder & Encrypted Storage** – map the folder, mark selected jobs Applied / Completed, review encrypted applied-job records.
4. **Resume preferences** – candidate-side display preferences.

Provider keys and applied-job records use AES-GCM-256 via WebCrypto with a non-extractable key automatically generated and kept in the browser profile (Windows DPAPI is not available to WebAssembly). The user does not create this everyday key. The portable `.phbackup` uses a separate password chosen during export. The Job Search screen no longer has the "Private API configuration" or "Applied-job folder" boxes; it loads decrypted provider config automatically when the folder is mapped.

All advertising (AdSense scripts, `AdBanner`, `ads.txt`, third-party ad script) has been removed.

## Dashboard, certificates, exams, identity and publishing

- **Dashboard (`/dashboard`)** – real figures from your own records: exam attempts, pass rate, average score, certificates, resume analyses and (when a folder is mapped) applied / closed jobs. Nothing is mock data.
- **Certificates** – issued automatically on a pass and from the Dashboard for any passed attempt without one. Each carries recipient, exam title, score, PASS status, date and a unique ID (`PH-yyyyMMdd-XXXXXXXX`). Use Print, then choose "Save as PDF".
- **Exams** – `.oef` files now live in `wwwroot/exams/` (no more `samples/`). `wwwroot/exams/index.json` lists the files the web app seeds into a visitor's library.
- **Deploy** – a GitHub Pages workflow must build the WebApp and publish its output. In repository settings choose Pages → Source: GitHub Actions. Creator commits changes to the configured branch; a workflow watching those paths can then deploy them. Static hosting does not create a server-side account database.
- **Windows Creator → GitHub** – File → *Publish to GitHub...* writes the exam to a temporary `.oef`, uploads it with `PUT /repos/{owner}/{repo}/contents/{path}` and adds it to `exams/index.json`. Create a fine-grained token limited to that single repository with **Contents: read & write**. The token is stored encrypted with Windows DPAPI in `%APPDATA%\OpenExamSuite\github-publish.json`.
- **Identity** – the app builds a `ClaimsPrincipal` (`NameIdentifier`, `Name`, `Email`, `identity_provider`) from sign-in and uses claims for identity. The owner configures shared public client IDs through Windows Creator; candidates do not configure authentication.

## Remembered sign-in, admin-only exam management, persistent dashboard

- **Remembered sign-in** – after Google's credential is verified once, the verified identity (not the Google token) is kept in `localStorage` (`professionalhub.session.v1`) with a 30-day sliding expiry. Signing out clears it. This is a convenience for the local profile, not a trusted server session.
- **Exam library is read-only for candidates** – `/exams` no longer offers Add exam, Duplicate or Remove. On every visit the library syncs with `wwwroot/exams/index.json`: new exams appear, changed files update, removed exams disappear. Ids are derived from the file name (`pub-<hash>`), so syncing cannot create duplicates. Older random `sample-*` entries are migrated and their attempts/certificates re-linked.
- **Administration lives in Windows Creator** – File → Website & sign-in settings → *Published exams*: Refresh, Duplicate selected, Remove selected (GitHub Contents API; deployment then updates the site). Publishing a new exam is unchanged.
- **Dashboard persistence** – the resume-analysis history and the job-folder ledger shared one IndexedDB (`professional-hub`) but each created only some of its stores; whichever opened first broke the other. Both now use one opener (schema v3, repairs existing databases). Storage persistence is requested from the browser, one unreadable record no longer hides the rest, and exam attempts/certificates are stamped with the signed-in account (records from older builds are claimed by the first user to open the Dashboard). After a browser restart the job-folder permission must be re-granted from a click: use *Restore folder access* on the Dashboard.
