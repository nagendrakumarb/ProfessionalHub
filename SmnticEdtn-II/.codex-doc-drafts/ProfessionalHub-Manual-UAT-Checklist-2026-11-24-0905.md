# Professional Hub Manual Acceptance Checklist

**Test scope begins:** Tuesday, 24 November 2026, 9:05 AM (user-provided cutoff)  
**Last updated:** 1 December 2026  
**Purpose:** Record end-to-end acceptance results for the current application. Follow the severity-first sequence below: Critical, Major, Normal, then Minimal. The application is static and does not require Python or a separately deployed OCR server. OCR is English-first Rust/WASM in a browser worker. Verified migration of legacy browser feature data into YAML is in scope; recovery and integrity checks must pass before old feature data is deleted. Prior results are historical and must be rerun against the current build.

## Suggested test sessions

Run these groups in order when practical. Use one dedicated test identity and provider per run, and prepare fake/sample data before starting.

| Session | Cases | What to prepare |
|---|---|---|
| 1. First run and account | A, B | A test Google account; a clean browser profile; Local Folder and Drive test locations if both are available. |
| 2. Appearance and navigation | C, L | Desktop and phone-sized viewport; keyboard; light, dark, and high-contrast themes. |
| 3. Resume, jobs, and exams | D, E, I | Fake PDF/DOCX resumes, sample job description, and test exam data. |
| 4. OCR, finance, and medical | F, G, M | Ground-truth English receipts and medical reports (digital text, clean scans, and difficult scans); fake transactions and health records. |
| 5. People, vault, inventory, and notes | N, O, P, Q | Fake contacts, vault proofs, household items, and reminder schedules. |
| 6. Insights, dashboard, and assistant | H, I, K | A small set of records in each report domain and a configured assistant provider if available. |
| 7. Network, integrations, and release | R, L, J | Online/offline mode, deployed GitHub Pages URL, and optional installed PWA. |

Cases that cannot be exercised because an external account, provider, device, or permission is unavailable should be **BLOCKED**, not silently marked PASS. Keep prior result notes as historical evidence; rerun them against the current build before release.

## UAT execution order by severity

Run these first in the listed order. Section letters refer to the detailed regression cases below. New IDs cover changes made after this checklist was drafted. Mark PASS, FAIL, BLOCKED, or NOT RUN. Build success alone is not feature acceptance.

### Critical — sign-in, data integrity, core records, no data loss

| Order | Case | Test and pass condition | Result / notes |
|---|---|---|---|
| C-01 | Google sign-in (A02-A06) | Sign in with the intended account in Debug and non-Debug; refresh, sign out/in, test account chooser and return route. Pass only if Google callback verification succeeds, the correct profile is active, and no yellow error/reload banner or raw exception appears. The recent verification-fetch fix is unverified until this passes. | |
| C-02 | Browser migration and recovery (new B14-B17) | In a disposable profile with legacy localStorage and vault-media records, connect the intended local/Drive source. Confirm recovery YAML, destination verification and integrity manifest precede deletion. Force a permission/write failure: original browser records must remain and retry must be available. Verify sign-in state and folder handle remain. | |
| C-03 | Storage/YAML and yellow-page regression (B01-B10, J05) | Connect/reconnect provider, disable/re-enable a feature, simulate unavailable access, and open protected routes. Pass only with clear recovery status and no component crash/yellow reload page. | |
| C-04 | Auto-save across spreadsheets (new U-01) | In every Radzen spreadsheet, add/edit/delete, leave the row, navigate away and reload. Pass if changes including deletions are saved in YAML with a clear saved/failed status; no batch Save is required. | |
| C-05 | Second-tab import and Task Center (S01-S06) | Submit supported file and pasted-text inputs from Finance and Medical. Confirm explicit Task Center submission, stable progress, template match/no-match behavior, returned spreadsheet data, and interruption behavior. OCR or extracted content remains subject to review. | |
| C-06 | Payment and accounting integrity (new U-03) | Start a contributor/bill payment handoff, abandon it, then submit sample mode, reference, actual amount, date and manual success/failure. No settlement math on abandonment; submitted under/overpayment reconciles exactly once. | |
| C-07 | Health-record integrity (G01-G06) | Add/edit/delete fake health and prescription records; verify person, date, units, reference ranges and YAML persistence. Imported/OCR values remain editable until confirmed. | |

### Major — task tracking, reminders, help, reports, essential flows

| Order | Case | Test and pass condition | Result / notes |
|---|---|---|---|
| M-01 | Task Center (S01-S06) | Submit each supported second-tab input type from modules that expose the shared Excel import control. Confirm task status/progress, then return results to the spreadsheet control; validate local processing behavior across navigation and refresh. | |
| M-02 | Reminders and missed history (N01-N07; new U-05) | Create one-time and cron reminders including long-term dates. Verify editable end date/minimum date, due alert, missed occurrence after app close/reopen, and history icon at top-right across pages. Memory assistant cue is brief, occasional, non-blocking and does not overlap controls. | |
| M-03 | Payment handoff and linked balances (new U-03) | Check Net Banking, credit/debit card and UPI handoff choices; verify pending amount/due date and linked Reminders entry for amounts owed to/from contributors. | |
| M-04 | Help assistant and chair progress (new U-06) | Test screen and field/control help, including spreadsheet controls. Guidance opens in a translucent, spaced animated assistant tooltip; no blank help, confusing toast/popup or yellow error. Menu loading detail uses the existing chair progress UI. | |
| M-05 | Insights and print (H01-H14; new U-07) | Verify report labels/totals against source data and print/PDF content. KrunchBox exception-report adaptation was stopped before specification; do not mark it implemented. Record any such report as NOT IMPLEMENTED until defined and built. | |
| M-06 | Vault/gallery YAML (O01-O07) | Save proof and gallery media, refresh/reconnect and reopen. Media persists through selected data source; no stale browser-only storage claim. Protected details still require passphrase. | |
| M-07 | Quick Capture (P04; new U-08) | Treat rows as untitled notes: paste multiline ideas, switch/revisit, search, close/reopen, edit and delete. Each change auto-saves without batch Save. | |
| M-08 | Exam, dashboard, schedule regression (H, I, N) | Verify scheduled exams, results/print, dashboard and insights after record changes; no stale totals, blank print preview, duplicate reminders or crash. | |

### Normal — broad feature, accessibility, layout, integrations

| Order | Case | Test and pass condition | Result / notes |
|---|---|---|---|
| N-01 | Local Folder and Drive (B02-B13) | Check paths/YAML, feature toggles, reconnect, provider separation and responsive settings. | |
| N-02 | Resume, job search and applications (D01-D15, E01-E08) | Use fake data; check analysis, matching, archives, filters, saved applications and backup/restore. | |
| N-03 | First-tab templates and mapping (S07-S10; F04/G04) | Download and upload the standard grid template, then create/use a saved mapper with a supported non-image file. Confirm mapping to existing grid fields and review/edit before saving. | |
| N-04 | Typed spreadsheet fields (F/G/N/O/P) | Verify date picker, numeric editor, dropdown and single/multiselect controls where appropriate; row save/delete and filtering work. | |
| N-05 | Communications/weather (Q01-Q04, R04) | Verify email/LinkedIn guidance, handoffs and weather cache; app does not claim it sent or published content directly. | |
| N-06 | Navigation, help spacing, contrast and accessibility (C, L, J) | Check primary navigation for Quick Capture, Reminders and Task Center; keyboard/focus, reduced motion, footer and help spacing at phone/tablet/desktop in themes. | |
| N-07 | GitHub Pages/PWA/offline (R01-R06) | Direct-load routes and verify WASM/assets, offline behavior, printing and safe cancellation of external handoffs. | |

### Minimal — polish and lower-risk edges

| Order | Case | Test and pass condition | Result / notes |
|---|---|---|---|
| L-01 | Fine visual details (C05-C08, L02-L05) | Review spacing, icon alignment, animation timing, chart labels, color combinations and minor viewport differences after higher priorities pass. | |
| L-02 | Optional providers/devices (C07, E06, K03, Q, R05) | If an external account, model provider or device is unavailable, mark BLOCKED rather than infer PASS. | |
| L-03 | Empty/error and uncommon valid inputs | Try empty reports, unsupported formats, invalid filters and less common valid data. Errors remain actionable and saved data remains intact. | |
## How to record results

For every case, mark one result: **PASS**, **FAIL**, **BLOCKED**, or **NOT RUN**. A PASS means the visible user flow and expected saved result both worked. If it fails, record the case ID, page, exact action, expected result, actual result, browser/OS, viewport, provider (Local Folder or Google Drive), and whether you used Debug or without Debug. Attach a screenshot or console error with personal data hidden.

Use a fresh, dedicated test folder for Local Folder and a separate `ProfessionalHub` folder in the test Google Drive account. Use fake finance/medical entries. Do not put real credentials or sensitive health data in screenshots. Google Drive YAML is readable by people with access to that Drive folder.

## A. Launch, Google sign-in, and route handling

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| A01 | Open the app signed out. Visit Home, then open an exam or another sign-in-required page. | Public resume tools remain usable where allowed. Protected pages lead to sign-in with a return path and show a friendly message, not a stack trace. | **PASS** — At `https://localhost:7001`, signed-out Home loaded. Opening `/exams` showed a clear sign-in prompt and its URL included a `returnUrl` back to `/exams`. No stack trace was reported. |
| A02 | Sign in with Google while running **Debug**. Refresh the page and navigate to `/dashboard`, `/exams`, and `/storage-settings`. | Same-tab sign-in survives refresh; no redirect loop, blank page, or `Permissions: Illegal invocation` error. | **BLOCKED —** Google verification failed with “Google could not verify this sign-in response.” Verification fetch initialization was adjusted and script versions bumped afterward; this remains unverified. Retry after hard refresh; record the exact callback error if it persists. |
| A03 | Repeat A02 running **without Debug**. | The same routes and refresh flow work in both launch modes. | |
| A04 | Sign out, then sign in again in the same browser. | Sign-out completes; sign-in restores only that Google profile’s mapped provider and data. No other profile’s page data or preferences appear. | |
| A05 | Open a protected page directly while signed out, then complete sign-in. | App returns to the requested page, or gives a clear next step if storage must be authorized. | |
| A06 | While signed out with a Google profile already active in the browser, open Google sign-in and choose **Use another account**. Sign in with a second test profile. | The account chooser allows another identity; Professional Hub displays the selected profile and uses only that profile's mapped data source. | |
| A07 | Open Home in a fresh tab and hard-refresh it; repeat by navigating back to `/` from another page. | A centered Professional Hub startup screen appears briefly, then the complete Home page loads. The SEO fallback text must not flash in a narrow/half-page layout. | **FAIL before fix** — Screenshot showed the static SEO fallback in a left-side panel with the rest of the view blank during startup. `index.html` now uses a centered startup screen and keeps fallback copy in `<noscript>`; retest pending. |

## B. Storage Settings, folder structure, YAML, and provider behavior

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| B01 | Sign in, open **Storage Settings**, inspect the provider cards and explanatory text. | Local Folder and Google Drive are clearly distinguished. Text explains that Google sign-in is identity and Drive needs separate authorization. | |
| B02 | Choose a new dedicated Local Folder and allow access. | App creates `Configuration` and `UserData` and the current `UserData/YYYY-MM` folder. It reports a useful success state. | |
| B03 | In Storage Settings, enable the needed feature switches and select **Apply**. | Missing YAML files are initialized; enabled files are listed. Existing YAML records are preserved. Turning a switch off blocks that feature without deleting its file. | |
| B04 | Open generated files using a text editor. Check `storage-config.yaml`, `storage-provider.yaml`, and one enabled feature file. | Files contain readable YAML values and expected user data. After migration, only sign-in/session state and the folder-access handle remain in browser storage; feature preferences and records use YAML. | |
| B05 | Change a setting, refresh, revisit Storage Settings. | Saved settings load from the selected provider. If browser permission needs reauthorization, a clear action is offered and the app does not show a raw exception. | |
| B06 | Refresh while using Local Folder, then reopen the app in the same signed-in profile. | The folder association is profile-specific. The app restores access when browser permission permits, otherwise asks for folder authorization without losing the mapping. | |
| B07 | Turn one feature off, visit its page, then turn it on and revisit. | Disabled feature gives a friendly unavailable/enable instruction. Re-enabling uses the prior YAML records. | |
| B08 | Connect Google Drive with the **same** Google identity as Professional Hub sign-in and approve the Drive prompt. | Drive connects, creates/uses a visible `ProfessionalHub` folder and writes YAML under `Configuration` and `UserData`. | |
| B09 | Confirm Drive’s `Configuration` and month folders in the Drive UI; edit/save a benign setting in the app, then read it back. | Saved YAML is visible in Drive and reloads correctly in Professional Hub. | |
| B10 | Refresh after connecting Drive. Then revoke Drive permission or wait for access to expire and try again. | Refresh requires reconnect/reauthorization when needed. Expired access gives a clear reconnect message; it does not expose raw tokens or a JS stack. | |
| B11 | Switch from Local Folder to Google Drive and back. | Switch between Local Folder and Google Drive and back. Switching is available after setup; providers remain separate stores with no silent copy, merge, or sync. Recheck stale browser mapping and deleted-folder recovery. | |
| B12 | Try Local Folder on another browser/device where the folder picker is unsupported. | The UI explains the browser limitation; Google Drive remains the cross-device option where configured. No blank or broken picker flow. | |
| B13 | Open Storage Settings at desktop and phone widths. Read each feature description and associated file list. | Descriptions make clear what each toggle controls: exam, job search/cache, provider configuration, applied jobs, resume, theme, site activity, finance, and medical data. | |
| B14 | In a disposable profile, seed old non-auth feature keys for tasks, reminders, weather, connectivity, alerts, and an IndexedDB vault proof; connect Local Folder. | Migration creates and verifies a recovery YAML snapshot, categorized YAML destinations, and integrity manifest; sign-in state and folder handle remain browser-side. | |
| B15 | Repeat migration to a test Google Drive source. Compare source entry/media counts and destination manifest; refresh and load each migrated feature. | Every migrated value/media item is available from Drive YAML and matches the recovery snapshot. No data is missing, duplicated, or assigned to another profile. | |
| B16 | Deny/revoke data-source access or simulate a destination write/verification failure during migration. | Migration status explains the failure and offers retry; original localStorage/IndexedDB records remain untouched until all destinations and manifest verify. The page stays usable without a yellow error screen. | |
| B17 | After a successful verified migration, refresh/reopen and retry. Inspect browser storage keys/databases. | Migration is idempotent; legacy feature keys and vault-media DB are cleared only after verification. Only authentication/session state and the folder-access handle remain. Recovery YAML remains available. | |

## C. Theme picker, premium styling, and responsive layout

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| C01 | In Storage Settings, select each theme family: Professional Light/Dark, High Contrast, Dracula, Nord, Monokai, One Dark Pro, Solarized Light/Dark, GitHub Light/Dark, Tokyo Night, Catppuccin Mocha/Latte, Gruvbox Dark/Light, Rosé Pine, Abyss, Quiet Light, and Cobalt2. | Each choice previews immediately across the app. Text, cards, links, and form controls remain readable. | |
| C02 | Try each accent: Teal, Blue, Violet, Purple, Cyan, Green, Lime, Yellow, Orange, Red, Pink, and Rose. | Accent preview updates and visible highlights use the selected color without breaking text contrast. | |
| C03 | Select a theme and accent, choose **Apply**, refresh, navigate to several pages. | The selected theme and accent reload from YAML and remain consistent across pages. | |
| C04 | Test High Contrast with keyboard navigation and focus indicators. | Focus, links, buttons, and form borders remain visible and operable. | |
| C05 | Inspect the Home resume upload/style section, Storage Settings, Configuration, Finance, Medical, Insights, Applications, and Feedback. | No oversized/native-looking unstyled control blocks, clipped text, broken card alignment, or obvious visual regression. | |
| C06 | Resize to 360×800 and 390×844 phone viewports, 768×1024 tablet, and 1366×768 or wider desktop. Try portrait and landscape. | Navigation, cards, forms, tables, charts, file inputs, and buttons adapt. No page-level horizontal scroll; table scrolling stays inside the table where needed. | |
| C07 | Test at least one Windows browser, Android Chrome, iOS Safari, and macOS Safari/Chrome if available. | Core layout and sign-in/storage flows are usable. Unsupported Local Folder access is explained and does not prevent supported-provider use. | |
| C08 | Enable OS/browser reduced-motion preference and inspect the logo. | Logo animation stops or is reduced while the mark remains visible. | |

## D. Resume upload, ATS analysis, matching, archive, and heading style

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| D01 | Signed out, upload a sample PDF and a sample DOCX and run ATS analysis. | Anonymous flow works without requiring personal storage. Results show score/grade, checks, evidence, and improvement guidance. | |
| D02 | Run the optional safe correction/rebuild actions and inspect the result/download. | Changes are reviewable; audit explains what changed. Generated file opens and the source facts are not invented. | |
| D03 | Use job match with pasted job-description text. Then use a public job URL or a selected search result. | Match score, matching terms, missing terms, and suggestions correspond to the selected job. URL failures are reported clearly. | |
| D04 | With a DOCX resume, select suggested improvements and produce a tailored DOCX. | Tailored document downloads, preserves the resume facts, and displays the tailoring audit. | |
| D05 | Sign in without connecting a provider and attempt a logged-in resume upload. | App explains that storage setup is required and provides a direct Storage Settings link. | |
| D06 | Connect storage, upload a resume while signed in, then check the current-resume display and provider folder. | Resume saves automatically without another folder prompt. Current resume name and saved status are shown. | |
| D07 | Upload a different resume to replace the current one. Inspect `UserData/Resume/Archive`. | Existing resume is copied into a unique date/time archive folder before the new current resume replaces it. | |
| D08 | Apply a solid heading style to a DOCX, then apply a gradient style. Inspect both current and archive copies. | Skills, Experience, Projects, and Education headings receive the chosen restrained style. Each change archives the previous version first. | |
| D09 | Try heading styling with a PDF and with an unsupported/corrupt file. | PDF is not edited; unsupported input produces a clear message and leaves the saved resume intact. | |
| D10 | Refresh and revisit Home after upload/style. | Current resume state and style status remain accurate; no duplicate or missing archive appears. | |
| D11 | Sign out. Upload a sample resume and run ATS, then run Job Match with a description that overlaps the resume skills. | Exam recommendations appear from resume skills (and job gaps on Job Match) without requiring sign-in or storage. The message offers sign-in as the way to filter exams already passed later. | |
| D12 | While signed out, run ATS and Job Match on a resume whose skills map to published exams. | Recommendations are visible. The app does not claim to know the anonymous user's exam history and does not block suggestions behind Storage Settings. | |
| D13 | Sign in as the resume owner, connect storage, and run ATS/Job Match. Create an Exam-mode passed attempt for one recommended exam, then repeat analysis. | Only that user's passed exam is removed from recommendations. Failed Exam-mode attempts and Practice-mode attempts do not suppress recommendations. Another user's passed attempt has no effect. | |
| D14 | Sign in, disconnect/deny access to storage, then run ATS/Job Match with a matching resume. | Resume-based suggestions still appear; a friendly message explains that passed-exam filtering needs the user's personal storage. No stack trace or raw storage exception appears. | |
| D15 | Sign in as one person and upload resumes with (a) matching first/last name, middle name omitted or abbreviated; (b) a different last name; (c) no detectable candidate name. | Only a matching owner resume is saved and enabled for ATS/Job Match. The other two are rejected, not saved, and actions remain disabled. Omitted/initial middle name is accepted when first and last names match. | |

## E. Job search, saved applications, and configuration

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| E01 | Open Job Match, choose role/keyword, location, and source(s); search. | Results reflect the selected filters/sources. Provider readiness/errors are visible and no source is silently selected when none is chosen. | |
| E02 | Apply local result filters for work mode, experience, category, salary, education, company, source, freshness, and location. | The visible result count and cards update consistently; clearing filters restores matching results. | |
| E03 | Select a result, save it to Applied Jobs, update status, and attach a tailored resume if available. | Saved record appears in `/applications` and Dashboard with correct status and resume association. | |
| E04 | Refresh Applications, search/filter the ledger, open/download the saved resume, and delete or change a record if available. | YAML-backed application data reloads accurately; actions affect only the selected record. | |
| E05 | In Configuration, edit personal role/location search options and save. Refresh Job Match. | Search settings reload and are used by Job Match. The page distinguishes search settings from provider credentials and result cache. | |
| E06 | Configure a provider credential using a test key if available; save, disable/enable provider, and revisit. | Key is persisted according to the current secure-config behavior, masked in the UI, and provider status changes appropriately. Never use a production secret in a test screenshot. | |
| E07 | Set job-result cache enabled/disabled and retention days; refresh and repeat a search. | Cache choice and retention persist; cached results appear only when enabled and remain distinguishable from fresh results. | |
| E08 | Use the YAML settings backup: create with a password of 12+ characters, download, then restore with correct and incorrect passwords in a test folder. | Backup validates, correct password restores supported settings, incorrect password gives a friendly error, and unrelated files/records are not overwritten. | |

## F. Finance and expenditure records

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| F01 | Enable Income and expenditure. Add a manual cash expense with date, category, amount, person/shop, unique reference, notes, and pasted text. | Record appears in the selected month and a `UserData/YYYY-MM/finance-records.yaml` file. | |
| F02 | Add an income record and an expense record. Try zero/negative/blank amount. | Income and expense are distinguished; invalid amount is rejected with a clear message. | |
| F03 | Try representative categories: D-Mart, Apollo/Medwin, retail/hardware/stationery/puja, water services, bakery/vegetables/snacks/tiffin, fuel/service, PhonePe/bank, utilities/tax/repair/miscellaneous. | Categories can be selected or entered; saved category and reference are shown in the monthly list. | |
| F04 | Download the CSV template. Inspect Month, Year, Date, Type, Category, Merchant, Reference, Source, Amount, and Notes; fill sample rows and import. | Template contains current configured month/year; imported rows land in month folders based on their transaction dates. Invalid rows produce a useful error. | |
| F05 | Use the first tab standard CSV template and saved Template Mapper; on the second tab submit a CSV, TXT, XLSX, PDF/DOCX, image, and pasted tab-separated content. | First-tab standard upload maps grid fields and remains editable with manual grid entry. Mapper maps source headings to existing grid headings; image files are excluded from mapping. Second-tab input is submitted explicitly to Task Center; a matching saved template generates/populates the sheet, while no match stops processing. Returned values populate the spreadsheet control only. OCR output remains reviewable and is not silently saved to business records. | |
| F06 | Export a month to CSV, including at least one assigned transaction and one itemized bill, then inspect/open the export. | The CSV remains readable and preserves receipt lines, printed totals, and contributor allocation data; it opens as a spreadsheet. | |
| F07 | Change financial-year start month to April, then January; refresh. | End month and end year calculate correctly (April→March; January→December of the same year). Setting persists in YAML. | |
| F08 | Switch month/year, edit/delete a test record, refresh and revisit. | Monthly navigation and deletion work; records remain in the correct calendar-month YAML file. | |
| F09 | Add two or more contributors, refresh the page, and return. Archive one contributor and restore them. | Contributor names, order/colors, and archive state persist. Archiving preserves historic assignments and restoration makes the person assignable again. | |
| F10 | Drag one ordinary income record onto a contributor, then drag an expense onto another. Drop a record on Unassigned to clear the assignment. | The contributor cards and unassigned amount update immediately; monthly income, expenditure, balance, and assignment totals stay correct after refresh. | |
| F11 | Select several ordinary records with the mouse checkboxes, drag one selected record onto a contributor, and then clear the selection. | All selected records are assigned together once; the correct total is reflected for that contributor without changing transaction amounts. | |
| F12 | Upload a text-based sample D-Mart bill with item names, item prices, and a printed total. Review and edit suggested items; add a tax/discount/rounding line if needed. | Extracted lines and printed total are presented as a draft. The app computes the line total and shows zero difference when reconciled; it does not claim OCR extraction is infallible. | |
| F13 | Deliberately make an item amount differ from the printed bill total, save the bill, reopen its lines, and correct it. | The difference is visibly shown; the saved bill remains reviewable and shows Reconciled after the correction is saved. | |
| F14 | Drag individual bill items to different contributors; drag the bill card to assign all items to one person; drag an item to Unassigned. | Contributor spending totals reflect item values; moving a receipt item moves only that line’s value, and whole-bill assignment can be refined by reassigning individual lines. | |
| F15 | Paste a known transcription from a handwritten receipt, then upload a handwritten/photo-only bill. Compare the recognized output with the source and correct it before save. | Pasted text can be edited and reconciled. OCR is English-only and may struggle with handwriting; unreadable fields remain for user review rather than being accepted as verified. No incorrect total or item is saved without explicit review. | |
| F16 | Open a non-itemized record, split it evenly between at least three contributors (use an amount that does not divide evenly to two decimal places), save, refresh, and verify. Then set custom shares whose sum is less than the record total; try a sum greater than the total. | Even split preserves the exact total to the cent; custom splits persist; the remaining amount stays unassigned; an over-allocation is rejected with a clear message and is not saved. | |

## G. Doctor visits and medical reports

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| G01 | Enable Doctor visits and medical reports. Add a doctor visit with facility, date, notes, and no numeric result. | A visit note can be saved and appears in the selected month. | |
| G02 | Add Blood Sugar, Thyroid, Urine Test, Urine Culture Test, and Blood Pressure values with units and reference ranges. | Values, date, type, units, facility, and ranges display and persist in `UserData/YYYY-MM/medical-records.yaml`. | |
| G03 | Paste report text or a handwritten-note transcription, save, refresh. | Pasted text remains associated with the record and is not presented as a diagnosis. | |
| G04 | Download the medical CSV template; import filled CSV rows with different dates/months. | Month/year template columns and field mapping work; records are grouped by recorded date and appear in the matching month. | |
| G05 | First tab: download the standard medical grid template, upload it, and add/edit a visit manually; then use a saved mapper with supported CSV/TXT/XLSX/PDF/DOCX input. Second tab: choose file or paste text, submit, and test a matching and non-matching header set. | First-tab imports map to existing grid fields and remain editable before save. Second-tab processing is handed to Task Center; a match dynamically creates/populates spreadsheet columns, and a no-match does not process. Results return to the spreadsheet control only. Image/scanned OCR remains a reviewable suggestion. | |
| G06 | Export monthly CSV, navigate prior/future months, delete a test row, refresh. | Export/navigation/deletion match the visible monthly records. | |

## H. Insights dashboard and Power BI-style report views

First create a few finance records, medical measurements, and resume analyses so each domain has data. The views are local report renderings, not a connection to Microsoft Power BI. Map visuals need location fields; Q&A is a small local query helper, not a general AI assistant.

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| H01 | Open `/insights`; switch between Finance, Medical, and Resume domains. | Only enabled domains are selectable; values correspond to the selected YAML records and refresh without changing source records. | |
| H02 | Select Cards, Multi-row card, KPI, Scorecard, and Gauge one by one. | Each view loads without errors and shows the expected measure/summary presentation. Note any choices that render identically. | |
| H03 | Select Table and Matrix. | Table shows detail rows; Matrix pivots labels against measures and totals repeated values for each cell. | |
| H04 | Select clustered bar, stacked bar, 100% stacked bar, clustered column, stacked column, and 100% stacked column. | Horizontal/vertical orientation and proportions are clear; values/labels are legible, especially on phone width. | |
| H05 | Select Line, Area, Stacked Area, Line and Clustered Column, and Line and Stacked Column. | Trend and area variants render; combo view shows bars with a line. Check date/category ordering and negative values. | |
| H06 | Select Pie and Donut. | Pie is a solid disk; Donut has a center hole; legend labels and amounts correspond to segments. | |
| H07 | Select Scatter, Waterfall, Ribbon, Treemap, and Funnel. | Each uses a distinct visual layout; labels and magnitudes remain readable with positive, negative, and zero values. | |
| H08 | Select Decomposition Tree and Key Influencers. | Views show the available local measure/category breakdowns and do not claim a statistical/causal model beyond the visible calculation. | |
| H09 | In Q&A ask for highest, lowest, count, and an unrecognized question. | Supported prompts return the matching simple aggregate; unsupported prompt explains fallback total behavior. | |
| H10 | Select Smart Narrative. | Summary reports data-point count, highest/lowest item, and combined value accurately. | |
| H11 | Select Map, Filled Map, Shape Map, Azure Maps, and ArcGIS Maps. | Without geo fields, each explains that location fields are required; no blank or fabricated map is shown. | |
| H12 | Select Paginated Report, then use Print / Save as PDF. | Tabular paginated view opens the browser print dialog; print and Save as PDF contain report content without app navigation/buttons. | |
| H13 | Print/PDF a chart view and inspect paper orientation, page breaks, and clipping. | Chart and labels are included as expected and remain readable. | |
| H14 | Repeat representative charts at phone/tablet/desktop sizes and in light/dark/high-contrast themes. | Chart area stays within viewport; no content is cut off and colors maintain contrast. | |

## I. Candidate profile, exam suite, dashboard, and result output

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| I01 | Open `/exams` after sign-in. Review prefilled name/email/photo, enter phone/address, upload a JPG/PNG photo, and save. | Required profile fields save and reload for that signed-in user; image preview and certificate profile gate update. | |
| I02 | Try an invalid email, missing phone/address/photo, and oversized/wrong-format photo. | Start is gated with missing fields stated; invalid files/values produce clear feedback and do not corrupt the saved profile. | |
| I03 | Search/filter the exam library; switch grid/list; open an exam’s details. | Published exam list loads, filters work, and exam details/sections/questions are consistent. | |
| I04 | Start practice with a chosen section/random subset, shuffle options/order, and optional timer. Pause/check answers where permitted. | Practice setup is honored; pause/reveal behavior follows exam settings; attempt is labeled practice. | |
| I05 | Start a real exam; answer, navigate, flag questions, review before submit, and submit. | Progress/flags persist for the attempt; review accurately shows unanswered/flagged items; exam mode enforces configured duration and full question set. | |
| I06 | Let a timed real exam expire. | It submits automatically and shows a clear result. | |
| I07 | Review result, missed questions, retake, and print/save result. | Score/pass result and section breakdown are consistent; review/missed practice/retake/print work. | |
| I08 | Pass a real exam and print certificate; inspect Results & Certificates and Dashboard. | Certificate record appears for the candidate and print output has correct identity, exam, date, and score. Practice does not issue a certificate. | |
| I09 | Use result-email flow. Create the password-protected result download and inspect the email draft without sending it. | File is downloaded and draft is prepared; app does not send email automatically or expose password in the email body. | |
| I10 | Open Dashboard after creating exam, certificate, resume analysis, applied-job and page-visit activity. | Dashboard summarizes available records; empty states are understandable; activity is isolated to the signed-in profile/provider. | |
| I11 | Export then import the Dashboard activity YAML backup in a test profile/provider. | Exported activity can be restored and is reflected in Dashboard without adding unrelated records. | |
| I12 | Pass a real exam. On the result screen choose **View achievement page**; also open the page from Results & certificates and Dashboard. | A polished achievement page shows the candidate, exam, pass score, date, certificate number, and exam sections. It matches the supplied badge-profile direction and clearly says it is a personal Professional Hub record, not a partner certification or independent verification. Contact details are not exposed. | Pending |
| I13 | On the achievement page choose **Download / print certificate**, then save as PDF. Inspect the saved file and return to the page. | The printable certificate uses the same badge-style visual identity, includes the result/date/reference and disclosure, and omits candidate email, phone, and address. | Pending |
| I14 | Copy the achievement page link. Refresh it with the same signed-in account and connected Data Source, then try it with a different test account or Data Source. | The owner can reopen the page. A nonmatching profile or missing Data Source sees a clear private-record/reconnect message and cannot see certificate data. The link is a private in-app page, not public third-party verification. | Pending |
| I15 | From a passing result, choose **Email result**, prepare the protected result file, and inspect the email draft. Do not send a real email during UAT. | The encrypted result downloads and a draft opens with the achievement-page link and clear profile/privacy limitations. The UI says the user must attach the file and send the draft; it does not promise automatic review, publication, or a partner credential. | Pending |

## J. Feedback, animation, and final cross-page regression

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| J01 | Open Feedback from the app. Select page/feature, rating, sentiment, and comment; choose **Open email draft**. | A prefilled draft opens in the configured mail app/browser handler. It is not sent automatically. | |
| J02 | Use **Copy details** and paste into a local text editor; try missing required feedback fields. | Copied details include selections/comments; missing values are validated accessibly. | |
| J03 | Visit several routes and inspect the Professional Hub navigation mark. | Seated mentor reviewing a resume is visible and animates subtly; navigation remains clickable and responsive. | |
| J04 | Open the installed PWA/home-screen icon, if installed. | Record whether the icon is static or animated; current animation is intended for the in-app mark, while platform launcher icons may remain static. | |
| J05 | Refresh on Home, Storage Settings, Finance, Medical, Insights, Applications, Dashboard, and Exams in Debug and non-Debug. | No unhandled exception, raw call stack, blank screen, or lost selected provider/theme. Any expected permission reauthorization is clearly explained. | |
| J06 | Clear only the dedicated test folder/provider data and repeat first-run setup. | Fresh setup initializes enabled YAML files. If legacy browser records exist, verified migration starts when a source is available and exposes status/retry in Storage Settings. |

## K. Floating Agent Chat panel

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| K01 | Open Agent Chat on desktop. Drag its left-edge resize handle left, then right. Focus the handle and use Left/Right/Home/End. Close/reopen and refresh. | The panel grows left and narrows right while the right edge stays anchored; keyboard resize works; width stays within safe bounds and is remembered. On a phone viewport the panel fits the screen and hides the desktop handle. | **Retest pending** — User screenshot showed no resize handle. Implementation added; visual UAT not yet performed. |
| K02 | At desktop and compact viewport widths, inspect the prompt, Attach, and Send controls, then submit a short message. | All controls remain inside the drawer without clipping; compact layouts stack the prompt above the action row. | **Retest pending** — User screenshot showed Send clipped. Composer layout updated; visual UAT not yet performed. |
| K03 | Save Local mode in Configuration with the model name blank and open chat. Then enter a model name, stop its service, reopen chat, and send `Hi`. Follow the installation link and inspect the local address and access-help route. | The chat shows clear, premium English setup guidance when the local model name is missing or service is unavailable. It includes the official installer link, saved local service address, model/start instructions, and Configuration link for browser-origin setup. Ordinary assistant messages remain provider-neutral. | Pending |

## L. App shell, menus, footer, and visual controls

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| L01 | Open each primary navigation group, including **More**. Choose an item from an open menu, then reopen it and click outside; repeat with Escape and keyboard navigation. | The selected route opens and the menu collapses after selection. Outside click/Escape closes it. Menu state does not remain stuck over the page.  | |
| L02 | Inspect **More** and adjacent toolbar/menu buttons in each theme, including hover, focus, active, and disabled states. | Controls look intentional and consistent; labels remain readable against their backgrounds in every theme and accent. No theme-colored fill makes button text disappear.  | |
| L03 | On a long page, start at the top, scroll down, pause, then scroll back up to the top. Repeat with a short page and on a phone viewport. | The footer starts below the visible viewport, becomes fixed/visible as the user scrolls down, and recedes below the viewport again when scrolling back to the top. It does not cover content or trap taps.  | |
| L04 | Use keyboard only to traverse navigation, menus, links, form controls, dialogs, and sticky-note formatting. Test visible focus and Escape where applicable. | Focus order follows the visual order, focus is always visible, controls have usable names, and dialogs/menu controls can be operated without a pointer.  | |
| L05 | Check buttons, links, inputs, dropdowns, validation messages, and toast notifications in light, dark, high-contrast, and several accent combinations. | Text and icons retain readable contrast across normal, hover, focus, selected, disabled, success, and error states.  | |

## M. OCR acceptance (Rust/WASM primary, English model)

Run these cases using the scan/image inputs in F and G. Use source documents with known text and values; record the expected text or critical fields beside the result. OCR must be evaluated by comparing its output to ground truth, not by whether it returns any text. The shipped app is intended to run OCR in-browser through Rust/WASM; Python installation/service is not a prerequisite and there is no EasyOCR/Python fallback.

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| M01 | From a clean browser profile, open OCR from Finance and then Medical. Keep network available for first use; inspect progress, errors, and model request. | Rust/WASM initializes in the browser, English recognition models load from the configured static model source and are cached. The UI gives progress or an actionable error; it does not ask the user to install Python or start a server.  | |
| M02 | Run OCR on the same clean printed English sample twice. Compare exact output and critical fields with the source. | Output is repeatable and legible, and critical dates, amounts, units, and totals can be checked before saving. Record character accuracy and every critical-field error; do not mark OCR acceptance PASS just because output is nonempty.  | |
| M03 | Test a varied sample set: clean print, small/faint print, rotated or skewed scan, phone photo, multi-page scan, handwriting, and non-English text. | English printed text is the supported target. Difficult handwriting/non-English input may be inaccurate or unsupported; uncertainty is not silently presented as verified data. Record per-sample accuracy and failure mode.  | |
| M04 | From OCR results, edit a wrong/missing field, remove a spurious row, and cancel without saving; then repeat and confirm. | Review is possible before persistence. Cancel leaves records unchanged; explicit confirmation saves only the reviewed values. Finance receipt reconciliation exposes any difference against the printed total.  | |
| M05 | After model files have been cached, switch to Offline Mode or disconnect the network and repeat OCR; then clear only the browser cache and retry offline. | Cached models permit the documented offline behavior; a clean cache without network reports a clear model-unavailable state and does not return fabricated text. Record observed behavior for the deployed build.  | |
| M06 | Deploy/use the static GitHub Pages build and run OCR there after a hard refresh, including a direct route load. | WASM and model assets resolve under the deployed base path, with correct MIME/loading behavior. No separate OCR project/service deployment is required; the app’s static assets and model source must be reachable.  | |

## N. Sticky notes and scheduled reminders

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| N01 | Open Sticky Notes with the feature enabled. Create several notes, edit titles and bodies, choose each color, and refresh. | Notes save automatically to the selected data source and reload with content and color intact. Editing one note does not overwrite another.  | |
| N02 | Edit a note body using normal text, bullets, numbered lists, Enter, Tab/indent, and paste. Click outside and refresh. | The note editor remains usable as a real editable note surface; list formatting and text remain readable and saved without raw markup or lost keystrokes.  | |
| N03 | Enter a date/time in note text and use its inline date link to schedule it. Also create a schedule from the schedule control. | The schedule dialog opens for the correct note and carries the selected date/time into the schedule. Save and cancel have distinct, predictable effects.  | |
| N04 | Schedule one-time, daily, weekdays, weekly, monthly, and valid custom five-field cron reminders. Set begin/end dates and no-expiry. | Schedule preview and summary match the chosen rule and date range. No-expiry disables the end date; invalid cron or end-before-start is rejected with a clear message.  | |
| N05 | Deny notification permission, then grant it; test a due reminder while the app is open and after closing/reopening the app. | Permission denial is explained and can be changed in browser settings. Due alerts surface while supported page/worker execution is active; document that a static site cannot guarantee server-side delivery while the browser is closed. Catch-up behavior is clear and does not duplicate alerts.  | |
| N06 | Delete a note and verify after refresh; disable and re-enable the feature in Data Source Settings. | Deleted note stays deleted. Disabling the feature blocks its page without deleting its YAML; re-enabling restores remaining notes.  | |
| N07 | Test the board and schedule dialog at desktop and narrow phone widths, with keyboard and reduced motion. | Notes remain readable and operable, controls are not clipped, and dialog can be closed and used without pointer-only interaction.  | |

## O. Directory, photo gallery, and personal vault

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| O01 | Create, edit, search, and delete fake directory entries with different entity types, relationships, phone/WhatsApp, email, birthday, address, and notes. Refresh. | Records persist in the selected data source; search finds relevant fields; editing affects the selected person. Deleting a person explains that already-linked records retain their saved person name.  | |
| O02 | Add gallery images with labels and optional person association; refresh, open/download, and delete an image. | Gallery images persist with the selected data source in YAML after refresh/reconnect; deletion removes only the selected image. |
| O03 | Create vault entries in several categories; associate entries with directory people; search/filter by text, category, and person. | Correct entries and associations display; opening a person’s vault from Directory applies the intended person filter.  | |
| O04 | Add protected details and a proof; lock, unlock with correct and incorrect passphrases, refresh, and lock again. | Protected details/proofs are encrypted with the vault passphrase; wrong passphrase does not reveal them. Lock hides them in the current tab. The passphrase is not persisted, and forgotten-passphrase loss is clearly understood.  | |
| O05 | Add, preview/open, download, and delete supported proof files. Repeat with unsupported/oversized files, then reconnect the selected data source and reopen a proof. | Valid operations work; errors are clear and do not corrupt vault records. Proofs persist through the selected source after migration. |
| O06 | Edit a vault record, attach/remove a proof, protect/unprotect details, acknowledge and snooze reminders; inspect audit history and run its integrity check. | Audit entries correspond to actions and integrity status is understandable. Treat the local hash-chain check as tamper-evidence within this app, not an independent trusted signature.  | |
| O07 | Create maturity, expiry, and renewal dates around 30, 7, 1, and 0 days away and an overdue date; snooze and acknowledge each alert. | The appropriate milestones appear once at each stage; snooze/acknowledge state persists and removes or delays only the selected alert.  | |

## P. Household stock and quick capture

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| P01 | Add inventory for medicine and non-medicine categories, including a custom type, person, unit, quantity, threshold, daily use, supplier lead time, and context. Edit/delete and refresh. | Values persist and validation rejects negative quantity/rate/threshold/lead time. Medicine links to the medical journal; other records remain independent.  | |
| P02 | Set current quantity below threshold, exactly at threshold, and above threshold; then set projected use during supplier lead time to cross the threshold. | Active alerts reflect current and projected stock rules. Changing quantity and saving updates the alert state.  | |
| P03 | Restock, snooze for each available interval, dismiss, refresh, and cause the item to become low again. | Each alert action affects only its item and is persisted as designed. A renewed low-stock condition can alert again after state changes; no duplicate/stale alert remains.  | |
| P04 | Add quick-capture entries with optional date, built-in keys, and a custom key; copy an entry, refresh, then delete it. | Values and optional fields persist; copy places the intended value on the clipboard; deletion remains after refresh. No automatic expiry/TTL is implied.  | |
| P05 | Exercise quick capture and stock on phone width, keyboard-only navigation, and offline after data is loaded. | Forms and actions fit the screen and remain usable. Previously loaded local data remains available according to selected provider behavior; operations that need provider/network access explain failures.  | |

## Q. Communications and regional weather/news

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| Q01 | Compose and send a test email while signed in to Google. | Gmail API sends only as the signed-in Google account; the displayed From identity is locked to that account. A different Google identity is rejected with a clear message before sending, not a raw exception.  | |
| Q02 | Open Configuration → LinkedIn Publishing; save and reload the client ID, redirect URI, API version, member author URN, and profile URL. | Values persist in communication settings. Direct publishing remains unavailable until a secure server-side OAuth/token exchange and publishing endpoint are deployed and LinkedIn grants required access; no client secret is stored in the browser.  | |
| Q03 | In Online Mode, search a city/region and load current weather, seven-day forecast, and local headlines; use an invalid region/network failure. | Current conditions and forecast correspond to selected region; news link/query is regional. Errors are readable and do not replace good cached data with fabricated results.  | |
| Q04 | Load a forecast, switch Offline Mode/disconnect network, refresh and revisit Weather. | The last browser-cached forecast remains available with a stale/offline indication; fresh weather/news requires Online Mode and a network connection.  | |

## R. Static deployment, offline operation, and external handoffs

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| R01 | On the published GitHub Pages site, open Home and directly load/refresh representative nested routes including `/medical-records`, `/reminders`, `/vault`, `/stock`, `/weather`, and `/applications`. | Client-side routes load after direct navigation/refresh; startup/404 handling does not expose raw fallback or leave a blank page. Assets resolve from the deployment base path.  | |
| R02 | Inspect the deployed OCR static files and run the M06 scenario. Confirm no Python installation or separate OCR hosting step is requested. | OCR WASM is part of the app deployment; model download/cache is the only documented first-use dependency. No backend-only feature is presented as available without its service.  | |
| R03 | Toggle Manual/Automatic Offline Mode; test representative cached and network-dependent pages and then restore Online Mode. | Mode indicator and behavior agree. Weather and remote model/provider calls explain network needs; local cached data is not represented as newly refreshed.  | |
| R04 | Trigger email, LinkedIn, WhatsApp, print, download, UPI intent, or hosted checkout handoffs where present. Cancel each external app/dialog. | Gmail completion is shown only after Gmail API confirmation. LinkedIn direct posting is unavailable until the server-side integration and provider approval exist. Other external handoffs remain pending until the target app/provider confirms them.  | |
| R05 | Install/open the PWA if available, refresh, use browser back/forward, and reopen a private route from a copied in-app URL. | App shell and navigation behave as deployed. Private records remain protected by sign-in/profile and provider checks; a copied route does not make personal content public.  | |
| R06 | With the app open, use browser DevTools Network to confirm app/WASM/model requests and then inspect the built static output for an unintended Python/runtime service dependency. | Browser app, WASM, and model assets are the runtime path. No Python service is needed. Record model source/network failures and any unexpected server dependency.  | |

## S. Spreadsheet templates, mapping, and Task Center

| ID | Steps | Expected result | Result / notes |
|---|---|---|---|
| S01 | In each applicable module, open Template Configuration; paste tab-separated headings, edit them, add columns manually, save multiple templates, and reopen them. | Templates persist and remain independently selectable; adding a template does not overwrite another. |
| S02 | On a first tab, download the standard template, fill it, upload it, then add and edit a row manually in the grid. | The downloaded fields match the current grid. Uploaded rows map to those fields and manual entry remains available. |
| S03 | Create a first-tab Template Mapper from a supported CSV, TXT, XLSX, PDF, or DOCX source to existing grid fields; run it with another file. | Source headings can be mapped to the grid's existing fields, saved and reused. Image-only files are not accepted by this mapper. Review mapped values before saving. |
| S04 | In a second tab, select Upload File and try supported CSV, TXT, XLSX, PDF, DOCX, and image inputs; then select Paste Free Text and paste tab-separated headings and rows. | Only the selected input is shown. Text wraps vertically while preserving tabs. Selecting a file or entering text does not auto-start processing; the explicit Submit to Task Center action is required. |
| S05 | Submit content whose detected header matches a saved second-tab template, then repeat with unrelated headings. | A match generates the sheet columns and populates the sheet. No match halts processing and shows a clear result; it does not create a guessed sheet. |
| S06 | Submit a long-running second-tab task; observe progress, leave and return through Task Center, then receive the result. | Progress does not flash. A prominent notice explains Task Center handling. Returned data populates only the Excel sheet control. Verify actual interruption/recovery behavior: parsing currently runs in the browser, so a reload or closed page may interrupt work; do not claim durable server queueing until implemented. |
| S07 | Repeat S01-S06 in Medical Records, Income & Expenditure, and every module using the shared Excel import control; check modules without a second tab. | Shared second-tab behavior is consistent; modules missing a second tab receive both import and first-tab mapper options where applicable. |
## Not included as passing features

- Legacy JSON migration: deliberately removed; do not test it.
- Full Microsoft Power BI engine, DAX, live Power BI service, or statistical key-influencer model: these are not part of this browser-local report implementation.
- Actual map rendering: current records do not provide location fields; map choices should explain that limitation.
- General natural-language AI Q&A: current Q&A is a limited local summary helper.
- Candidate profile backup/restore controls shown in the supplied screenshot: the current `/exams` candidate profile source does not expose those controls. Do not mark them as working; report as **missing/not present** if they are still required. Configuration YAML backup and Dashboard activity backup are separate implemented flows.
- EasyOCR's Python runtime, Python installation, a separately deployed OCR backend, and non-English OCR: these are not part of the static-site OCR runtime. Rust/WASM English OCR must pass the ground-truth acceptance cases in M before OCR is accepted as reliable.
- Guaranteed reminders while the browser is closed, direct LinkedIn publishing and payment settlement, direct LinkedIn publishing, and confirmed payment settlement: these require external services or user handoff and must not be recorded as completed by opening a draft/intent alone.
- Legacy browser vault-media migration: verify B14-B17. Do not clear browser source records if destination verification fails.

## Send results back

Reply with case IDs and status, for example:

```text
A02 PASS — Edge / Windows 11 / Debug
B08 FAIL — Drive consent returned to Storage Settings; message: ...
C01 FAIL — Nord selected but text stayed light gray on light background; screenshot attached
H11 PASS — all map choices explained missing location fields
```

For a failure, include the smallest repeatable steps and exact message. Do not include passwords, OAuth tokens, API keys, real medical records, or personal resume content.


