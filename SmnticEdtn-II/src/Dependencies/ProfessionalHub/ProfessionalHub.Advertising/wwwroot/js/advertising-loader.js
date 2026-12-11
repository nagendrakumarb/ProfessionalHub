(function (window, document) {
    "use strict";

    // Published site settings are accepted only when signed by the Creator Owner key.
    // No visitor-controlled localStorage overrides are read or written.
    const CONFIG_URL = "_content/ProfessionalHub.Advertising/advertising-config.signed.json";
    const KEY_URL = "_content/ProfessionalHub.Advertising/owner-public-key.pem";
    const state = { config: null, verified: false, ready: null, providerScript: null };

    function decodeBase64(value) {
        const binary = atob(value);
        const bytes = new Uint8Array(binary.length);
        for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
        return bytes;
    }
    function pemBytes(pem) {
        const clean = String(pem || "").replace(/-----BEGIN PUBLIC KEY-----|-----END PUBLIC KEY-----|\s/g, "");
        return decodeBase64(clean);
    }
    async function verifyPublishedConfiguration() {
        if (!window.crypto || !crypto.subtle) throw new Error("Secure signature verification is unavailable.");
        const [configResponse, keyResponse] = await Promise.all([
            fetch(new URL(CONFIG_URL, document.baseURI), { cache: "no-store" }),
            fetch(new URL(KEY_URL, document.baseURI), { cache: "no-store" })
        ]);
        // No signed publication means advertising is intentionally OFF. Treat the
        // expected 404s as a normal disabled state rather than a console warning.
        if (configResponse.status === 404 || keyResponse.status === 404) return null;
        if (!configResponse.ok || !keyResponse.ok) throw new Error("Signed advertising settings could not be loaded.");
        const envelope = await configResponse.json();
        const pem = await keyResponse.text();
        if (envelope.format !== "OpenExamSuite.SignedConfiguration" ||
            envelope.version !== 1 || envelope.algorithm !== "RSA-PSS-SHA256" ||
            !envelope.payload || !envelope.signature) throw new Error("Signed advertising settings have an unsupported format.");
        const key = await crypto.subtle.importKey("spki", pemBytes(pem),
            { name: "RSA-PSS", hash: "SHA-256" }, false, ["verify"]);
        const payload = decodeBase64(envelope.payload);
        const valid = await crypto.subtle.verify({ name: "RSA-PSS", saltLength: 32 },
            key, decodeBase64(envelope.signature), payload);
        if (!valid) throw new Error("Advertising settings signature is invalid.");
        const config = JSON.parse(new TextDecoder().decode(payload));
        if (config.provider !== "GoogleAdSense" ||
            typeof config.enabled !== "boolean" || typeof config.siteApproved !== "boolean")
            throw new Error("Advertising settings are invalid.");
        return config;
    }
    function validPublisherId(value) { return /^ca-pub-\d{16}$/.test(String(value || "")); }
    function clearPlacements() {
        document.querySelectorAll("[data-ph-ad-slot]").forEach(element => {
            element.replaceChildren();
            element.hidden = true;
            delete element.dataset.phMountedSlot;
        });
    }
    function setVerificationMeta(publisherId) {
        let meta = document.querySelector('meta[name="google-adsense-account"]');
        if (!meta) {
            meta = document.createElement("meta");
            meta.name = "google-adsense-account";
            document.head.appendChild(meta);
        }
        meta.content = publisherId;
    }
    function loadGoogleScript(publisherId) {
        if (state.providerScript && state.providerScript.isConnected) return Promise.resolve();
        return new Promise((resolve, reject) => {
            const script = document.createElement("script");
            script.async = true;
            script.src = "https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js?client=" + encodeURIComponent(publisherId);
            script.crossOrigin = "anonymous";
            script.dataset.phAdvertisingProvider = "GoogleAdSense";
            script.onload = () => { state.providerScript = script; resolve(); };
            script.onerror = () => { script.remove(); reject(new Error("Google AdSense script could not be loaded.")); };
            document.head.appendChild(script);
        });
    }
    async function mount(element, slotName) {
        const config = state.config;
        if (!state.verified || !config || !config.enabled || !config.siteApproved || config.verificationMode) {
            element.hidden = true; element.replaceChildren(); return false;
        }
        const slot = config.ads && config.ads[slotName];
        if (!slot || !validPublisherId(config.publisherId)) {
            element.hidden = true; element.replaceChildren(); return false;
        }
        await loadGoogleScript(config.publisherId);
        if (element.dataset.phMountedSlot === String(slot)) return true;
        element.replaceChildren();
        const ad = document.createElement("ins");
        ad.className = "adsbygoogle";
        ad.style.display = "block";
        ad.dataset.adClient = config.publisherId;
        ad.dataset.adSlot = String(slot);
        ad.dataset.adFormat = "auto";
        ad.dataset.fullWidthResponsive = "true";
        element.appendChild(ad);
        element.dataset.phMountedSlot = String(slot);
        element.hidden = false;
        try { (window.adsbygoogle = window.adsbygoogle || []).push({}); return true; }
        catch (error) { element.replaceChildren(); element.hidden = true; delete element.dataset.phMountedSlot; throw error; }
    }
    async function refresh() {
        await state.ready;
        if (!state.verified || !state.config || !state.config.enabled || !state.config.siteApproved || state.config.verificationMode) {
            clearPlacements(); return false;
        }
        await Promise.all(Array.from(document.querySelectorAll("[data-ph-ad-slot]"))
            .map(element => mount(element, element.dataset.phAdSlot)));
        return true;
    }
    async function reloadPublishedConfiguration() {
        try {
            state.config = await verifyPublishedConfiguration();
            state.verified = !!state.config;
            if (!state.config) {
                clearPlacements();
                return true;
            }
            if (state.config.verificationMode && validPublisherId(state.config.publisherId))
                setVerificationMeta(state.config.publisherId);
            if (state.config.verificationMode) {
                // Verification mode publishes the ownership meta tag only; never request ads.
                clearPlacements();
            } else if (state.config.enabled && state.config.siteApproved && validPublisherId(state.config.publisherId)) {
                await loadGoogleScript(state.config.publisherId);
            } else clearPlacements();
        } catch (error) {
            state.config = null;
            state.verified = false;
            clearPlacements();
            console.warn("[ProfessionalHub advertising] Disabled:", error.message);
        }
        if (state.verified && state.config && state.config.enabled && state.config.siteApproved && !state.config.verificationMode)
            await Promise.all(Array.from(document.querySelectorAll("[data-ph-ad-slot]"))
                .map(element => mount(element, element.dataset.phAdSlot)));
        return true;
    }
    state.ready = reloadPublishedConfiguration();
    // Re-read the published switch periodically so an OFF publication reaches open tabs.
    window.setInterval(() => { reloadPublishedConfiguration(); }, 60000);

    window.professionalHubAdvertising = Object.freeze({
        ready: () => state.ready,
        refresh,
        reloadPublishedConfiguration,
        disable: () => { clearPlacements(); return true; },
        status: async () => {
            await state.ready;
            const c = state.config || {};
            return { verified: state.verified, enabled: !!(state.verified && c.enabled && c.siteApproved && !c.verificationMode),
                provider: c.provider || null, siteApproved: !!c.siteApproved,
                verificationMode: !!c.verificationMode, publisherConfigured: validPublisherId(c.publisherId) };
        }
    });
})(window, document);
