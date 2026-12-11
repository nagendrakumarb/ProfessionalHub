# ProfessionalHub.Advertising

A static-only Google AdSense adapter. It adds no .NET service, assembly, NuGet package, backend, or database.

## Plug in

The WebApp project imports `build/ProfessionalHub.Advertising.targets` and its `index.html` loads the adapter script. The MSBuild target copies these static assets into the published site under `_content/ProfessionalHub.Advertising/`.

Add placements only in suitable public-facing locations:
```html
<div class="ph-ad-slot" data-ph-ad-slot="dashboard" aria-label="Advertisement" hidden></div>
<div class="ph-ad-slot" data-ph-ad-slot="learning" aria-label="Advertisement" hidden></div>
<div class="ph-ad-slot" data-ph-ad-slot="practice" aria-label="Advertisement" hidden></div>
```
A placement remains hidden unless a valid signed configuration enables it and supplies its slot ID.

## Creator-controlled ON/OFF

1. In Creator, open **File > Owner signing key…** and create the Owner key once. The Owner key window also lets you export the public verification key.
2. Open Creator > Advertising.
3. Keep the master switch OFF until AdSense approves the site. Enter the public publisher ID and optional ad unit IDs.
4. Save settings, then select **Publish signed advertising settings**.
5. Creator signs the configuration with the private Owner key protected by Windows DPAPI. The private key is never published. Creator uploads only the public key and signed configuration.
6. To turn ads OFF, clear the master switch and publish again.

The browser loads ads only after Web Crypto verifies the RSA-PSS/SHA-256 signature and the signed configuration says both `enabled` and `siteApproved` are true. Missing files, invalid signatures, unsupported providers, or verification errors fail closed (OFF). There are no localStorage overrides or public enable/save methods for visitors. The loader rechecks the published switch every 60 seconds and on page load.

A published OFF configuration clears adapter-managed placements. A third-party script already executed by the browser cannot be guaranteed to unload or cancel in-flight requests. Existing open tabs therefore stop creating placements after the next refresh check; new visits see the published state immediately after deployment/cache propagation.

## Settings

- `enabled`: Creator master switch.
- `provider`: currently `GoogleAdSense`.
- `siteApproved`: confirmation set by the Creator operator only after Google approval.
- `verificationMode`: enables the AdSense site-verification meta tag without serving ads.
- `publisherId`: public AdSense publisher ID (never a secret).
- `ads`: optional ad unit IDs for dashboard, learning, and practice placements.

Google approval and account setup remain in AdSense. This adapter does not bypass Google's eligibility, policy, consent, or serving controls. Keep the site's privacy/cookie disclosures accurate and review Google's current publisher requirements before enabling.

## Unplug

Remove the MSBuild import from the WebApp project, remove the script tag from `index.html`, and remove optional placement elements. The host has no compile-time dependency on this plug-in.

## .NET 11 note

This traditional Blazor project uses the MSBuild `.targets` import for static assets. It does not use the .NET 11 file-based app `#:include` directive.
