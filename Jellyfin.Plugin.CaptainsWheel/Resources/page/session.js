// Sends requests to the server as the signed-in account.
//
// This page is on the same origin as Jellyfin's web client, so it can use the sign-in that the web
// client has stored. Without one, for example if a link to the page is opened in another browser,
// people sign in on this page and that token is stored separately.

import { readStorage, writeStorage } from './storage.js';

const JELLYFIN_CREDENTIALS_KEY = 'jellyfin_credentials'; // written by Jellyfin's web client

// The plugin was called Movie Wheel before version 1.6. With other names people would be signed out.
const OWN_TOKEN_KEY = 'movie_wheel_token';
const DEVICE_ID_KEY = 'movie_wheel_device';

let ownToken = readStorage(OWN_TOKEN_KEY);
let serverId = null;

async function getServerId() {
    if (!serverId) {
        const response = await fetch('System/Info/Public', { credentials: 'omit' });
        if (response.ok) {
            serverId = (await response.json()).Id;
        }
    }
    return serverId;
}

/** Gets the token that Jellyfin's web client has stored for this server, or null. */
async function getJellyfinToken() {
    const id = await getServerId();
    const credentials = readStorage(JELLYFIN_CREDENTIALS_KEY);
    if (!id || !credentials) return null;

    try {
        // The web client can be signed in to several servers.
        const server = JSON.parse(credentials).Servers?.find(({ Id }) => Id === id);
        return server?.AccessToken || null;
    } catch (err) {
        console.warn('[CaptainsWheel] cannot read the sign-in of the web client', err);
        return null;
    }
}

function getDeviceId() {
    const storedId = readStorage(DEVICE_ID_KEY);
    if (/^[0-9a-f]{32}$/.test(storedId ?? '')) return storedId;

    const bytes = crypto.getRandomValues(new Uint8Array(16));
    const id = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('');
    writeStorage(DEVICE_ID_KEY, id);
    return id;
}

function getAuthorizationHeader(token) {
    const parts = ['Client="Captain\'s Wheel"', 'Device="Browser"', `DeviceId="${getDeviceId()}"`, 'Version="1.0.0"'];
    if (token) {
        parts.push(`Token="${encodeURIComponent(token)}"`);
    }
    return 'MediaBrowser ' + parts.join(', ');
}

function send(path, token, method, body) {
    const headers = { Authorization: getAuthorizationHeader(token) };
    if (body) {
        headers['Content-Type'] = 'application/json';
    }
    return fetch(path, {
        method,
        headers,
        body: body && JSON.stringify(body),
        credentials: 'omit',
        cache: method === 'GET' ? 'no-cache' : 'no-store'
    });
}

/**
 * Sends a request as the signed-in account.
 * @param {string} path The path, relative to the server's base URL.
 * @param {string} [method] The HTTP method.
 * @param {object} [body] The body, which is sent as JSON.
 * @returns {Promise<Response>} The response. Its status is 401 if nobody is signed in.
 */
export async function sendRequest(path, method = 'GET', body = undefined) {
    const jellyfinToken = await getJellyfinToken();
    if (jellyfinToken) {
        const response = await send(path, jellyfinToken, method, body);
        if (response.status !== 401 || !ownToken) return response;
    }
    return ownToken ? send(path, ownToken, method, body) : new Response(null, { status: 401 });
}

/**
 * Signs in on this page.
 * @param {string} username
 * @param {string} password
 * @returns {Promise<string|null>} An error message, or null on success.
 */
export async function signIn(username, password) {
    let response;
    try {
        response = await send('Users/AuthenticateByName', null, 'POST', { Username: username, Pw: password });
    } catch (err) {
        console.error('[CaptainsWheel] failed to sign in', err);
        return "Can't reach Jellyfin. Check your connection.";
    }

    if (response.status === 401) return "That name or password isn't right.";
    if (!response.ok) return "Jellyfin didn't allow that sign-in.";

    ownToken = (await response.json()).AccessToken;
    writeStorage(OWN_TOKEN_KEY, ownToken);
    return null;
}

/** Ends the sign-in that was made on this page. */
export async function signOut() {
    if (ownToken) {
        try {
            await send('Sessions/Logout', ownToken, 'POST');
        } catch (err) {
            // Forget the token anyway: whoever signs out may be on a shared device.
            console.warn('[CaptainsWheel] could not end the session on the server', err);
        }
    }
    ownToken = null;
    writeStorage(OWN_TOKEN_KEY, null);
}

/** Whether the sign-in was made on this page. Others can only be ended in Jellyfin. */
export async function hasOwnSignIn() {
    return !!ownToken && !(await getJellyfinToken());
}

// Another tab has switched accounts.
window.addEventListener('storage', event => {
    if (event.key === JELLYFIN_CREDENTIALS_KEY || event.key === OWN_TOKEN_KEY) {
        window.location.reload();
    }
});
