(function (window, document) {
    "use strict";

    // Read-only published settings. No visitor-controlled localStorage overrides are used.
    const CONFIG_URL = "_content/ProfessionalHub.Advertising/advertising-config.json";
    const state = { config: null, valid: false, ready: null, providerScript: null };

    async function loadPublishedConfiguration() {
        const response = await fetch(new URL(CONFIG_URL, document.baseURI), { cache: "no-store" });
        if (response.status === 404) return null;
        if (!response.ok) throw new Error("Advertising settings could not be loaded.");
        const config = await response.json();
        if (config.provider !== "GoogleAdSense" ||
            typeof config.enabled !== "boolean" ||
            typeof config.siteApproved !== "boolean" ||
            typeof config.verificationMode !== "boolean" ||
            typeof config.publisherId !== "string" ||
            !config.ads || typeof config.ads !== "object")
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
        if (!state.valid || !config || !config.enabled || !config.siteApproved || config.verificationMode) {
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
        if (!state.valid || !state.config || !state.config.enabled || !state.config.siteApproved || state.config.verificationMode) {
            clearPlacements(); return false;
        }
        await Promise.all(Array.from(document.querySelectorAll("[data-ph-ad-slot]"))
            .map(element => mount(element, element.dataset.phAdSlot)));
        return true;
    }
    async function reloadPublishedConfiguration() {
        try {
            state.config = await loadPublishedConfiguration();
            state.valid = !!state.config;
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
            state.valid = false;
            clearPlacements();
            console.warn("[ProfessionalHub advertising] Disabled:", error.message);
        }
        if (state.valid && state.config && state.config.enabled && state.config.siteApproved && !state.config.verificationMode)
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
            return { valid: state.valid, enabled: !!(state.valid && c.enabled && c.siteApproved && !c.verificationMode),
                provider: c.provider || null, siteApproved: !!c.siteApproved,
                verificationMode: !!c.verificationMode, publisherConfigured: validPublisherId(c.publisherId) };
        }
    });
})(window, document);
