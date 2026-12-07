# Optional advertising adapter

ProfessionalHub advertising is an isolated browser-side capability. It is disabled by default and does not require a server, database, Blazor business-service dependency, or provider SDK package.

## Configuration

Edit `wwwroot/advertising-config.json`:

- `enabled`: master ad-serving switch; keep false until the site is approved.
- `provider`: currently `GoogleAdSense`; the provider boundary allows another adapter to be added later.
- `siteApproved`: set true only after the provider's site status is Ready.
- `verificationMode`: enables the Google site-ownership verification path without enabling ad placements.
- `publisherId`: public Google publisher ID in the form `ca-pub-XXXXXXXXXXXXXXXX`.
- `ads`: ad-unit slot IDs created in AdSense, keyed by logical placement name.

No private API key, password, OAuth secret, or service credential belongs here. A publisher ID and ad-unit slot ID are public identifiers embedded in browser ad code.

## Google AdSense setup

1. Add the production site in AdSense.
2. Copy the publisher ID (the `ca-pub-...` value) into `publisherId`.
3. Set `verificationMode` to true and publish. The adapter adds the AdSense account meta tag and can load the AdSense verification script. Alternatively, use the AdSense-provided ads.txt or Search Console ownership method.
4. Request review in the AdSense account. This application cannot submit or approve the site on Google's behalf.
5. Only after AdSense reports the site as Ready, set `siteApproved` and `enabled` to true.
6. Create ad units in AdSense and put their slot IDs in the matching `ads` entries. Add the Razor component only where a placement is intentionally wanted:
   `<AdvertisingSlot Slot="learning" />`

An empty slot ID means no ad is rendered at that placement.

## Runtime plug / unplug

Open the browser developer console:

- `await professionalHubAdvertising.disable()` — immediately hides and clears all adapter-managed placements and prevents further placements in this page session.
- `await professionalHubAdvertising.enable()` — enables placements when the published configuration says the site is approved.
- `await professionalHubAdvertising.status()` — reports the current state.
- `await professionalHubAdvertising.refresh()` — retries registered placements.
- `await professionalHubAdvertising.resetToPublishedConfiguration()` — clears the browser-local override and returns to the published configuration.

The runtime OFF operation is immediate for ProfessionalHub-managed placements. A third-party script that has already executed cannot be guaranteed to be fully unloaded or have in-flight network activity recalled; the adapter prevents new slot creation and removes its rendered placements. For a site-wide OFF state for every visitor, publish `enabled: false` in the static configuration.

## Important

- Keep ads disabled until the site is approved. Verification is not approval.
- Do not place ads on private, sensitive, or task-critical screens. Add slots only to suitable content areas.
- Provider review, consent requirements, ad policies, and account approval remain the provider's responsibility.
- The adapter fails closed: missing configuration, unknown providers, missing IDs, and provider errors leave the application usable without ads.
