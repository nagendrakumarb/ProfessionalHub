# ProfessionalHub.Advertising

Standalone Razor Class Library for optional browser-side advertising. Configuration, JavaScript, reusable components, styles, and provider-specific code live in this project, not in WebApp.

## Host integration

Reference this project from the Blazor WebAssembly host and include its static asset:
```html
<script src="_content/ProfessionalHub.Advertising/js/advertising-loader.js"></script>
```
Import `ProfessionalHub.Advertising.Components` where a placement is used. Library assets are served from `_content/ProfessionalHub.Advertising/`.

## Configuration

Edit this project's `wwwroot/advertising-config.json`:
- `enabled`: master ad switch; false by default.
- `provider`: currently `GoogleAdSense`.
- `siteApproved`: set true only after the provider reports Ready.
- `verificationMode`: site verification without ad placements.
- `publisherId`: public publisher ID, for example `ca-pub-XXXXXXXXXXXXXXXX`.
- `ads`: ad-unit IDs keyed by placement name.

Do not put private keys, passwords, OAuth secrets, or service credentials in public configuration.

## Placement

Add only to suitable public content pages:
```razor
<AdvertisingSlot Slot="learning" />
```
An empty slot ID keeps the placement hidden.

## Runtime plug / unplug

`professionalHubAdvertising` exposes `enable()`, `disable()`, `status()`, `refresh()`, `enableVerification()`, and `resetToPublishedConfiguration()`. OFF immediately hides/removes library-managed placements. A third-party script already executed cannot be guaranteed to unload or cancel in-flight requests. Publish `enabled: false` for site-wide OFF.

## Provider boundary and safety

Google AdSense is the first provider implementation. Other providers must be implemented and tested inside this library before they are considered supported. The adapter fails closed, is disabled by default, and must not be placed on private, sensitive, or task-critical screens. Provider review and approval happen in the provider's own account.
