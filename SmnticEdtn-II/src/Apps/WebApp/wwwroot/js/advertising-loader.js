(function (window, document) {
    "use strict";

    const CONFIG_URL = new URL("advertising-config.json", document.baseURI).toString();
    const OVERRIDE_KEY = "professionalhub.advertising.override.v1";
    const state = {
        config: null,
        ready: null,
        providerScript: null,
        active: false,
        mounted: new WeakMap()
    };

    function readOverride() {
        try {
            const raw = window.localStorage.getItem(OVERRIDE_KEY);
            return raw ? JSON.parse(raw) : null;
        } catch {
            return null;
        }
    }

    function effectiveConfig() {
        const base = state.config || {};
        const override = readOverride();
        return override && typeof override === "object"
            ? { ...base, ...override, ads: { ...(base.ads || {}), ...(override.ads || {}) } }
            : base;
    }

    function validPublisherId(value) {
        return /^ca-pub-\d{16}$/.test(String(value || ""));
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

    function removeVerificationMeta() {
        document.querySelectorAll('meta[name="google-adsense-account"][data-ph-ads="true"]').forEach(x => x.remove());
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
            script.onerror = () => {
                script.remove();
                reject(new Error("Google AdSense script could not be loaded."));
            };
            document.head.appendChild(script);
        });
    }

    async function ensureProvider(mode) {
        await state.ready;
        const config = effectiveConfig();
        if (String(config.provider || "").toLowerCase() !== "googleadsense")
            throw new Error("The selected advertising provider has no installed adapter.");
        if (!validPublisherId(config.publisherId))
            throw new Error("Add your Google AdSense publisher ID to advertising-config.json first.");

        if (mode === "verification") {
            if (!config.verificationMode)
                throw new Error("Google AdSense verification mode is disabled in advertising-config.json.");
            setVerificationMeta(config.publisherId);
            await loadGoogleScript(config.publisherId);
            return true;
        }

        if (!config.enabled || !config.siteApproved)
            return false;

        await loadGoogleScript(config.publisherId);
        return true;
    }

    async function mount(element, slotName) {
        await state.ready;
        const config = effectiveConfig();
        if (!config.enabled || !config.siteApproved || !state.active) {
            element.hidden = true;
            element.replaceChildren();
            return false;
        }

        const slotId = config.ads && config.ads[slotName];
        if (!slotId) {
            element.hidden = true;
            element.replaceChildren();
            return false;
        }

        await ensureProvider("ads");
        if (element.dataset.phMountedSlot === String(slotId)) return true;

        element.replaceChildren();
        const ad = document.createElement("ins");
        ad.className = "adsbygoogle";
        ad.style.display = "block";
        ad.dataset.adClient = config.publisherId;
        ad.dataset.adSlot = String(slotId);
        ad.dataset.adFormat = "auto";
        ad.dataset.fullWidthResponsive = "true";
        element.appendChild(ad);
        element.dataset.phMountedSlot = String(slotId);
        element.hidden = false;

        try {
            (window.adsbygoogle = window.adsbygoogle || []).push({});
            state.mounted.set(element, true);
            return true;
        } catch (error) {
            element.replaceChildren();
            element.hidden = true;
            delete element.dataset.phMountedSlot;
            throw error;
        }
    }

    async function refresh() {
        await state.ready;
        const slots = Array.from(document.querySelectorAll("[data-ph-ad-slot]"));
        await Promise.all(slots.map(element => mount(element, element.dataset.phAdSlot)));
    }

    async function enable() {
        await state.ready;
        const config = effectiveConfig();
        if (!config.siteApproved)
            throw new Error("Advertising remains off until the provider marks this site Ready and siteApproved is set to true.");
        if (!validPublisherId(config.publisherId))
            throw new Error("Add your Google AdSense publisher ID before enabling advertising.");
        window.localStorage.setItem(OVERRIDE_KEY, JSON.stringify({ enabled: true }));
        state.active = true;
        await ensureProvider("ads");
        await refresh();
        return true;
    }

    function disable() {
        state.active = false;
        try { window.localStorage.setItem(OVERRIDE_KEY, JSON.stringify({ enabled: false })); } catch { }
        document.querySelectorAll("[data-ph-ad-slot]").forEach(element => {
            element.replaceChildren();
            element.hidden = true;
            delete element.dataset.phMountedSlot;
        });
        return true;
    }

    async function enableVerification() {
        return ensureProvider("verification");
    }

    function resetToPublishedConfiguration() {
        try { window.localStorage.removeItem(OVERRIDE_KEY); } catch { }
        state.active = !!(state.config && state.config.enabled && state.config.siteApproved);
        return refresh();
    }

    state.ready = fetch(CONFIG_URL, { cache: "no-store" })
        .then(response => {
            if (!response.ok) throw new Error("Advertising configuration could not be read.");
            return response.json();
        })
        .then(config => {
            state.config = config || {};
            state.active = !!(effectiveConfig().enabled && effectiveConfig().siteApproved);
            return state.config;
        })
        .catch(error => {
            state.config = { enabled: false, provider: "GoogleAdSense", siteApproved: false };
            state.active = false;
            console.warn("[ProfessionalHub advertising] Disabled:", error.message);
            return state.config;
        });

    window.professionalHubAdvertising = Object.freeze({
        ready: () => state.ready,
        enable,
        disable,
        refresh,
        enableVerification,
        resetToPublishedConfiguration,
        status: async () => {
            await state.ready;
            const config = effectiveConfig();
            return {
                enabled: !!(state.active && config.enabled && config.siteApproved),
                provider: config.provider || null,
                siteApproved: !!config.siteApproved,
                verificationMode: !!config.verificationMode,
                publisherConfigured: validPublisherId(config.publisherId)
            };
        }
    });

    // The configuration can optionally provide the verification meta tag. Mark it so
    // an explicit reset can remove only the tag this adapter created.
    state.ready.then(() => {
        const config = effectiveConfig();
        if (config.verificationMode && validPublisherId(config.publisherId)) {
            let meta = document.querySelector('meta[name="google-adsense-account"]');
            if (!meta) {
                meta = document.createElement("meta");
                meta.name = "google-adsense-account";
                meta.dataset.phAds = "true";
                document.head.appendChild(meta);
            }
            meta.content = config.publisherId;
        }
    });
})(window, document);
