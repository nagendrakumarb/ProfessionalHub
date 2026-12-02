# Professional Hub Exam Achievement Page — FSD and TSD

**Feature:** Open Exam Suite certificate experience  
**Status:** Implemented in the client; build and browser UAT pending  
**Hosting boundary:** Static Blazor WebAssembly with user-selected Local Folder or Google Drive Data Source; no certificate server or third-party issuer is integrated.

## Functional requirements

1. A passing real exam creates a personal achievement record in the candidate's selected Data Source. Practice attempts do not issue certificates.
2. The result screen, Results & certificates list, and Dashboard link to a navigable achievement page.
3. The page uses a badge-profile visual treatment inspired by the supplied reference: an achievement badge, candidate identity/photo, issuer, exam/version, passing score, completion date, certificate number, exam-section topics, and related personal achievements.
4. The candidate may copy the page address and open the print view to download/save a PDF. The printable certificate uses the same badge design language.
5. The page requires an authenticated profile, the same Data Source, and an exact match between the certificate's stored owner ID and the signed-in identity. Missing access receives a clear sign-in or reconnect message. A nonmatching profile does not receive certificate data.
6. Do not show candidate email, phone, or address on the achievement page or certificate artwork. These remain only in the candidate's protected source record/result submission when needed.
7. The page and certificate must say that this is a Professional Hub personal exam achievement record. Do not imply a third-party certification, accreditation, employer endorsement, or independent verification.
8. The result-email action downloads the encrypted result and opens an email draft; it does not send email, review an achievement, or publish a public profile automatically. The draft includes the private achievement-page URL and explains its access limits.

## Technical design

- `StoredCertificate` in `exam-certificates.yaml` remains the source record. `OwnerId` is the SHA-256-derived signed-in subject key already used by exam history. Certificates created on pass already store candidate, exam, result, profile photo, date, and certificate number.
- `Pages/Exams/CertificateAchievement.razor` handles `/exams/certificate/{CertificateNumber}`. It is authorized and reads the connected Data Source, computes the current owner key from the authentication principal, and loads only the certificate whose number and owner both match.
- Related achievements are drawn only from the same owner's certificates. Exam section names are read from the matching stored exam when available.
- `Pages/Exams/ExamSimulator.razor` adds a result-page link and includes the page URL in the result mail draft. `Pages/Dashboard.razor` exposes the same page from attempt/certificate history.
- `wwwroot/js/openexam-storage.js` renders the print-ready badge-style certificate in a browser popup. All interpolated text and image URLs are HTML escaped; candidate phone, address, and email are not included.
- The page URL is private and Data Source dependent. Sharing its address does not publish certificate content to the internet; an external recipient cannot verify the candidate unless a future hosted verification/publishing service is implemented.

## Manual acceptance cases

See section I, cases I12–I15 in `ProfessionalHub-Manual-UAT-Checklist-2026-11-24-0905.md`.

1. Pass a real exam and open the page from results, certificate history, and Dashboard.
2. Save/print its PDF and inspect visual fidelity and absence of contact details.
3. Refresh with the matching profile/Data Source, then use a different test profile or unavailable Data Source and confirm access is denied safely.
4. Prepare (but do not send) the encrypted email draft and confirm its instructions, link, and disclosure are accurate.

The grouped manual checklist places these cases in session 3 (exam workflow), with direct-route and static-hosting checks in session 7. Run I12–I15 together using a dedicated candidate and Data Source, then include `/exams/certificate/{CertificateNumber}` in R01 on the deployed GitHub Pages site. Keep the negative checks (practice attempt, wrong owner, unavailable Data Source, and hidden contact information) as release gates; a successful page load alone is not sufficient.

## Known limit and future publishing option

Because GitHub Pages is static and the current product has no backend, client email cannot add a page to a public certificate directory. The implemented page is generated from the candidate's own Data Source and protected by the matching login. A public, independently verifiable listing would require a deliberate publication workflow, a review/consent boundary, and a trusted public data store or signed verification artifact. Do not put private candidate details or editable client-supplied claims into a public static catalog.
