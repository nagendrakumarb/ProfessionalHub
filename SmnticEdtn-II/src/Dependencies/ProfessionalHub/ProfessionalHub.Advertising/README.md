# ProfessionalHub.Advertising

This project contains a static AdSense adapter prototype. **It is intentionally not loaded by the current Professional Hub website.** The published site remains ad-free until Google approves the site and the publisher has completed the required policy, privacy, and consent work.

## Policy boundary

Google's AdSense programme policies prohibit placing AdSense code in software applications and on non-content-based pages. Professional Hub is primarily an interactive Blazor application. Therefore:

- Do not load the AdSense adapter from the Blazor application shell (`index.html`).
- Do not add ad placements to Dashboard, navigation, forms, personal records, job-application workflows, exam screens, alerts, or other application UI.
- Do not enable ads on application routes just because they have URLs.
- Any future AdSense use must be separately assessed and limited to eligible, standalone public editorial pages with meaningful publisher content, and only after Google approval and applicable consent controls are in place.
- Do not set `siteApproved=true` or enable the provider merely to test production ads.

Official policy references:
- [AdSense programme policies](https://support.google.com/adsense/answer/48182?hl=en-GB)
- [Google Publisher Policies](https://support.google.com/adsense/answer/10502938?hl=en-GB)
- [Make sure your site's pages are ready for AdSense](https://support.google.com/adsense/answer/7299563?hl=en-GB)

## Current state

- The configuration template is disabled by default (`enabled=false`, `siteApproved=false`).
- The WebApp no longer loads `advertising-loader.js` from its Blazor application shell.
- No public application screen contains an active AdSense placement.
- The AdSense ownership meta tag is published in the homepage `<head>`.
- The authorized seller declaration is published at the website root as `/ads.txt`.
- The loader and signature-verification code remain in this repository as an inactive prototype. Creator now exposes a Web Settings > Advertising workflow that signs and publishes the owner-verification configuration and public verification key. Live ad placement publication is explicitly blocked for the interactive application routes; the dashboard, learning and practice slot controls are disabled. All AdSense slot elements have been removed from the interactive Dashboard and exam screens; no interactive application route carries an ad slot. The signed loader remains inactive in the Blazor application shell. Browser acceptance verifies that missing or tampered signed configuration fails closed and that verification-only mode publishes ownership metadata without loading ad placements. A future live-ad release requires separately eligible public editorial pages, a page-level allowlist, Google approval, and applicable consent controls.

## Future implementation requirements

Before any future public-content-page monetization is enabled:

1. Confirm with the current Google policies that the selected page is eligible publisher content and not part of the software application UI.
2. Complete Google's site review and account setup.
3. Implement and verify any required regional consent and preference controls, including a Google-certified CMP where required.
4. Use the exact publisher and ad-unit details supplied by AdSense.
5. Keep advertisements visually distinct from editorial content and away from navigation or action controls.
6. Verify that no ads appear on application routes, private-data screens, or other prohibited inventory.
7. Test the published output and confirm the signed configuration fails closed when missing or invalid.

## Unplug

The adapter is currently not loaded by the website. To remove the prototype entirely, remove the MSBuild import from `ProfessionalHub.csproj`, remove this project, and remove any Creator references after checking for dependencies.

