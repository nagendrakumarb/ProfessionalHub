# ProfessionalHub.Advertising

A static-only advertising plug-in for ProfessionalHub. It contains no .NET project, DLL, assembly, NuGet package, backend, or database.

## Plug in

1. Import `build/ProfessionalHub.Advertising.targets` from the host `.csproj`.
2. Add this one script reference to the host `wwwroot/index.html`:
   ```html
   <script src="_content/ProfessionalHub.Advertising/js/advertising-loader.js"></script>
   ```
3. Add a placement only where appropriate:
   ```html
   <div class="ph-ad-slot" data-ph-ad-slot="learning" aria-label="Advertisement" hidden></div>
   ```

The MSBuild import copies the library's static files into the published host web root under `_content/ProfessionalHub.Advertising/`. The source files remain in this separate library folder. No assembly is referenced or loaded.

## Unplug

Remove the single `<Import ...ProfessionalHub.Advertising.targets />` from the host project and the script tag from `index.html`. Remove any optional `data-ph-ad-slot` placement elements. The host has no compile-time or runtime dependency on this plug-in.

## Runtime ON/OFF

The adapter is OFF by default in `wwwroot/advertising-config.json`. After provider approval and configuration:
- `await professionalHubAdvertising.enable()`
- `professionalHubAdvertising.disable()`
- `await professionalHubAdvertising.status()`
- `await professionalHubAdvertising.refresh()`
- `await professionalHubAdvertising.enableVerification()`
- `await professionalHubAdvertising.resetToPublishedConfiguration()`

OFF hides and clears adapter-managed placements immediately. A third-party script already executed by the browser cannot be guaranteed to unload or cancel in-flight requests. The published configuration's `enabled: false` is the site-wide default OFF switch.

## Configuration

Edit `wwwroot/advertising-config.json`:
- `enabled`: master ad-serving switch; false by default.
- `provider`: currently `GoogleAdSense`.
- `siteApproved`: set true only after the provider marks the site Ready.
- `verificationMode`: provider site verification without ad placements.
- `publisherId`: public publisher ID only; never put secrets here.
- `ads`: optional ad-unit IDs keyed by placement name. Empty IDs keep placements hidden.

Google AdSense is the first implemented provider. Other providers require their own adapter implementation and verification path in this folder before being considered supported. Provider approval itself is performed in the provider's account.

## .NET 11 note

The .NET 11 `#:include` directive applies to file-based apps. It is not a way to include source files in this traditional Blazor `.csproj` application. This plug-in instead uses an MSBuild `.targets` import to include static files at build/publish time, without adding an assembly reference.
