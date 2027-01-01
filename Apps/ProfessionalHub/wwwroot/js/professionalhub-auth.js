const googleCredentialKey = 'professionalhub.google.credential';
const googleNonceKey = 'professionalhub.google.nonce';
const authSessionKey = 'professionalhub.auth.session';
const automaticSignInKey = 'professionalhub.google.automatic-sign-in';
const rememberedIdentityKey = 'professionalhub.auth.remembered-identity';
// sessionStorage is reserved for the active authentication session and temporary callback state.
// Feature data, preferences, history, and caches belong in mapped-folder JSON files.
let sessionIdentity = null;
let googleSigningKeysPromise;
let googleSigningKeysFetchedAt = 0;
let automaticSignInAttempted = false;
let activeSignInNonce = null;
let activeSignInFlow = 'manual';
let activeReturnUrl = '/storage-settings';
let automaticSignInReceiver = null;
let crossTabSignOutReceiver = null;

// If the user explicitly signs out in another tab, remove its cached profile
// from this tab as well. The storage event is intentionally cross-tab only.
window.addEventListener('storage', event => {
    if (event.key !== rememberedIdentityKey || event.newValue !== null) return;
    clearSession();
    window.professionalHub?.sessionFolder?.clearActive();
    window.dispatchEvent(new Event('professionalhub:external-signout'));
    void crossTabSignOutReceiver?.invokeMethodAsync('OnExternalSignOut');
});

async function activateUserFolder(identity, clientId) {
    if (identity?.subject && window.professionalHub?.sessionFolder) {
        try { await window.professionalHub.sessionFolder.activate(identity.subject, clientId, identity.emailVerified ? identity.email : ""); }
        catch (error) { console.warn('The saved folder mapping could not be restored.', error); window.professionalHub.sessionFolder.clearActive(); }
    }
}

function callbackUri(returnUrl) {
    const base = new URL(document.querySelector('base')?.getAttribute('href') || '/', window.location.origin);
    const uri = new URL('auth/callback/google', base);
    if (typeof returnUrl === 'string' && returnUrl.startsWith('/') && !returnUrl.startsWith('//')) uri.searchParams.set('returnUrl', returnUrl);
    return uri.toString();
}

function loadGoogleIdentity() {
    if (window.google?.accounts?.id) return Promise.resolve();
    return new Promise((resolve, reject) => {
        const existing = document.querySelector('script[data-professionalhub-google]');
        if (existing) {
            existing.addEventListener('load', resolve, { once: true });
            existing.addEventListener('error', () => reject(new Error('Google sign-in could not be loaded.')), { once: true });
            return;
        }
        const script = document.createElement('script');
        script.src = 'https://accounts.google.com/gsi/client';
        script.async = true;
        script.defer = true;
        script.dataset.professionalhubGoogle = 'true';
        script.onload = resolve;
        script.onerror = () => reject(new Error('Google sign-in could not be loaded.'));
        document.head.appendChild(script);
    });
}

async function signInWithGoogle(config, returnUrl) {
    if (!config?.clientId) throw new Error('Google sign-in is not set up for this site yet. Contact the site owner.');
    await loadGoogleIdentity();
    const buttonHost = document.getElementById('google-signin-button-host');
    if (!buttonHost) throw new Error('The Google sign-in button could not be displayed. Reload the page and try again.');
    buttonHost.hidden = false;
    buttonHost.replaceChildren();
    activeSignInNonce = crypto.randomUUID();
    activeSignInFlow = 'manual';
    activeReturnUrl = returnUrl;
    automaticSignInReceiver = null;
    // If the return-sign-in prompt is still open, dismiss it before rendering the explicit button.
    try { window.google.accounts.id.cancel(); } catch { }
    sessionStorage.setItem(googleNonceKey, activeSignInNonce);
    window.google.accounts.id.initialize({
        client_id: config.clientId,
        nonce: activeSignInNonce,
        auto_select: false,
        // Keep the explicit sign-in flow on Google's account chooser. Returning
        // users must be able to select a different Google identity.
        use_fedcm_for_button: false,
        button_auto_select: false,
        callback: handleGoogleCredential
    });
    // A narrow generic button avoids suggesting the current browser account as
    // the only option. Google opens its account chooser after the user clicks.
    window.google.accounts.id.renderButton(buttonHost, {
        type: 'standard', theme: 'outline', size: 'large',
        text: 'signin_with', shape: 'rectangular', width: 180
    });
}

function handleGoogleCredential(response) {
    if (!response?.credential || !activeSignInNonce) return;
    if (activeSignInFlow === 'automatic') {
        void completeAutomaticSignIn(response.credential, activeSignInNonce);
        return;
    }
    sessionStorage.setItem(googleCredentialKey, response.credential);
    sessionStorage.setItem(googleNonceKey, activeSignInNonce);
    window.location.assign(callbackUri(activeReturnUrl));
}

async function completeAutomaticSignIn(credential, nonce) {
    try {
        const identity = await readGoogleIdentity(credential, nonce, automaticSignInReceiver.clientId);
        sessionIdentity = identity;
        sessionStorage.setItem(authSessionKey, JSON.stringify(identity));
        try { localStorage.setItem(rememberedIdentityKey, JSON.stringify(identity)); } catch { /* Same-tab sign-in still works if persistent storage is unavailable. */ }
        await activateUserFolder(identity, automaticSignInReceiver.clientId);
        await automaticSignInReceiver.dotNet.invokeMethodAsync('OnAutomaticSignInCompleted', identity);
    } catch {
        // Keep the saved Google sign-in preference; the normal button remains available.
    }
}

export function registerCrossTabSignOut(dotNetReceiver) { crossTabSignOutReceiver = dotNetReceiver; }

export async function tryAutomaticSignIn(config, dotNetReceiver) {
    if (automaticSignInAttempted) return false;
    automaticSignInAttempted = true;
    // The verified profile is restored from rememberedIdentityKey in getUser().
    // Do not launch One Tap/FedCM: its transient "Authorizing" UI can appear
    // during navigation and compete with restoring the selected data provider.
    return false;
}

function clearSession() {
    sessionIdentity = null;
    sessionStorage.removeItem(authSessionKey);
    sessionStorage.removeItem(googleCredentialKey);
    sessionStorage.removeItem(googleNonceKey);
}

function decodeBase64Url(value) {
    const padded = value.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - value.length % 4) % 4);
    return Uint8Array.from(atob(padded), char => char.charCodeAt(0));
}

async function readGoogleIdentity(credential, expectedNonce, clientId) {
    const parts = credential.split('.');
    if (parts.length !== 3) throw new Error('Google returned an invalid sign-in credential.');
    const header = JSON.parse(new TextDecoder().decode(decodeBase64Url(parts[0])));
    const claims = JSON.parse(new TextDecoder().decode(decodeBase64Url(parts[1])));
    if (header.alg !== 'RS256' || !header.kid) throw new Error('Google returned an unsupported sign-in credential.');
    const audienceMatches = claims.aud === clientId || (Array.isArray(claims.aud) && claims.aud.includes(clientId));
    const now = Date.now() / 1000;
    if (!['accounts.google.com', 'https://accounts.google.com'].includes(claims.iss)
        || !audienceMatches || (Array.isArray(claims.aud) && claims.azp && claims.azp !== clientId)
        || !claims.sub || !Number.isFinite(Number(claims.exp)) || Number(claims.exp) <= now - 60
        || (claims.nbf && Number(claims.nbf) > now + 60)
        || claims.nonce !== expectedNonce)
        throw new Error('Google sign-in could not be validated for this site.');

    const fetchSigningKeys = async (forceRefresh = false) => {
        if (!forceRefresh && googleSigningKeysPromise && Date.now() - googleSigningKeysFetchedAt < 50 * 60 * 1000)
            return googleSigningKeysPromise;
        const keyResponse = window.professionalHub?.connectivity?.fetchGoogleSigningKeys
            ? window.professionalHub.connectivity.fetchGoogleSigningKeys(forceRefresh ? 'reload' : 'default')
            : fetch('https://www.googleapis.com/oauth2/v3/certs', { cache: forceRefresh ? 'reload' : 'default' });
        googleSigningKeysPromise = keyResponse.then(response => {
            if (!response.ok) throw new Error('Google sign-in could not be validated right now.');
            return response.json();
        }).then(data => {
            if (!Array.isArray(data.keys)) throw new Error('Google returned an invalid signing-key set.');
            googleSigningKeysFetchedAt = Date.now();
            return data;
        }).catch(error => { googleSigningKeysPromise = null; googleSigningKeysFetchedAt = 0; throw error; });
        return googleSigningKeysPromise;
    };
    let keys = await fetchSigningKeys();
    let jwk = keys.keys.find(key => key.kid === header.kid && key.kty === 'RSA' && (!key.alg || key.alg === 'RS256'));
    // Google rotates signing keys. Retry once without the browser HTTP cache
    // before treating a newly issued credential as invalid.
    if (!jwk) {
        keys = await fetchSigningKeys(true);
        jwk = keys.keys.find(key => key.kid === header.kid && key.kty === 'RSA' && (!key.alg || key.alg === 'RS256'));
    }
    if (!jwk) throw new Error('Google sign-in used an unknown signing key.');
    const publicKey = await crypto.subtle.importKey('jwk', jwk, { name: 'RSASSA-PKCS1-v1_5', hash: 'SHA-256' }, false, ['verify']);
    const signed = new TextEncoder().encode(`${parts[0]}.${parts[1]}`);
    const valid = await crypto.subtle.verify('RSASSA-PKCS1-v1_5', publicKey, decodeBase64Url(parts[2]), signed);
    if (!valid) throw new Error('Google sign-in credential signature is invalid.');
    return {
        subject: claims.sub,
        name: claims.name || claims.given_name || '',
        email: claims.email || '',
        emailVerified: claims.email_verified === true,
        phone: claims.phone_number || '',
        address: typeof claims.address === 'string' ? claims.address : (claims.address?.formatted || ''),
        picture: claims.picture || '',
        provider: 'google'
    };
}

export async function signIn(provider, config, returnUrl) {
    if (provider === 'local') throw new Error('Use the local-account sign-in form.');
    if (provider !== 'google') throw new Error('Unsupported sign-in provider.');
    return signInWithGoogle(config.google, returnUrl);
}

export async function completeSignIn(provider, config) {
    if (provider !== 'google') throw new Error('Only Google sign-in is supported.');
    const credential = sessionStorage.getItem(googleCredentialKey);
    const nonce = sessionStorage.getItem(googleNonceKey);
    if (!credential || !nonce) {
        sessionStorage.removeItem(googleCredentialKey);
        sessionStorage.removeItem(googleNonceKey);
        throw new Error('Google did not return a complete sign-in response. Start sign-in again.');
    }
    const identity = await readGoogleIdentity(credential, nonce, config.google.clientId);
    sessionIdentity = identity;
    sessionStorage.setItem(authSessionKey, JSON.stringify(identity));
    try {
        localStorage.setItem(automaticSignInKey, 'true');
        localStorage.setItem(rememberedIdentityKey, JSON.stringify(identity));
    } catch { /* Current-tab sign-in still works if persistent browser storage is unavailable. */ }
    await activateUserFolder(identity, config?.google?.clientId);
    // The one-time credential is no longer needed once the identity is verified and remembered.
    sessionStorage.removeItem(googleCredentialKey);
    sessionStorage.removeItem(googleNonceKey);
    return identity;
}

export async function getUser(config) {
    const clientId = config?.google?.clientId;
    if (sessionIdentity?.subject) { await activateUserFolder(sessionIdentity, clientId); return sessionIdentity; }
    // Remember the verified Google profile in this browser profile so new tabs/windows
    // do not require another sign-in. No Google credential or Drive access token is stored.
    try {
        const remembered = JSON.parse(localStorage.getItem(rememberedIdentityKey) || 'null');
        if (remembered?.subject && (remembered?.provider === 'local' || (remembered?.provider === 'google' && clientId))) {
            sessionIdentity = remembered;
            sessionStorage.setItem(authSessionKey, JSON.stringify(remembered));
            await activateUserFolder(sessionIdentity, clientId);
            return sessionIdentity;
        }
    } catch { /* Continue with the session/callback restore paths below. */ }
    // Restore the same-tab authentication session after a page refresh.
    try {
        const saved = JSON.parse(sessionStorage.getItem(authSessionKey) || 'null');
        if (saved?.subject && (saved?.provider === 'local' || (saved?.provider === 'google' && clientId))) {
            sessionIdentity = saved;
            await activateUserFolder(sessionIdentity, clientId);
            return sessionIdentity;
        }
    } catch { sessionStorage.removeItem(authSessionKey); }
    if (!clientId) return null;
    // The callback route alone owns one-time Google callback state. Do not
    // inspect or clear its credential here: app-wide auth checks may run
    // before SignInCallback calls completeSignIn and would race verification.
    return null;
}

export async function signOut() {
    clearSession();
    try {
        localStorage.removeItem(automaticSignInKey);
        localStorage.removeItem(rememberedIdentityKey);
    } catch { }
    window.professionalHub?.sessionFolder?.clearActive();
    window.google?.accounts?.id?.disableAutoSelect?.();
    return true;
}
