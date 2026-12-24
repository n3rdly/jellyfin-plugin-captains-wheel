import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { afterEach, beforeEach, test } from 'node:test';

import { JSDOM } from 'jsdom';

const script = await readFile(new URL('../../Jellyfin.Plugin.CaptainsWheel/Resources/client/home.js', import.meta.url), 'utf8');

const WHEEL = '#/details?id=7b0c0c645b0e4a530000000000000001';
const REQUEST = { type: 'captains-wheel-play', id: 'abc', kind: 'Episode', positionTicks: 700 };

let window;
let played;
let warnings;
let containers; // sets up containers for tiles, as the web client does

// Jellyfin's web client, with a container that plays tiles the way its own do.
beforeEach(async () => {
    ({ window } = new JSDOM('<!doctype html><body></body>', { url: 'http://jellyfin.test/web/', runScripts: 'outside-only' }));
    window.ApiClient = { serverId: () => 'server' };
    played = [];
    warnings = [];
    window.console.warn = message => warnings.push(message);
    containers = new window.MutationObserver(() => {
        window.document.querySelector('[is="emby-itemscontainer"]')?.classList.add('itemsContainer');
    });
    containers.observe(window.document.body, { childList: true });
    window.document.addEventListener('click', ({ target }) => {
        if (target.matches('[is="emby-itemscontainer"] > .itemAction[data-action="play"]')) {
            played.push({ ...target.dataset });
        }
    });
    window.eval(script);
    await goTo(WHEEL);
});

afterEach(() => window.close());

const getFrame = () => window.document.querySelector('#captains-wheel-frame');
const wait = () => new Promise(resolve => setTimeout(resolve, 20));

async function goTo(hash) {
    window.location.hash = hash;
    await wait();
}

async function send(data, options) {
    window.dispatchEvent(new window.MessageEvent('message', { data, origin: window.location.origin, source: getFrame().contentWindow, ...options }));
    await wait();
}

test('the wheel is open for as long as its address is', async () => {
    assert.ok(getFrame());
    await goTo('#/home');
    assert.equal(getFrame(), null);
});

test('the wheel can play its winner, which closes the wheel and opens the page of the item', async () => {
    await send(REQUEST);

    assert.deepEqual(played, [{ action: 'play', id: 'abc', serverid: 'server', type: 'Episode', mediatype: 'Video', positionticks: '700' }]);
    assert.equal(window.location.hash, '#/details?id=abc');
    assert.equal(getFrame(), null);
    assert.equal(window.document.querySelector('[is="emby-itemscontainer"]'), null);
    assert.deepEqual(warnings, []);
});

test('the page of the item still opens if Jellyfin can no longer be made to play it', async () => {
    containers.disconnect();
    await send(REQUEST);

    assert.equal(window.location.hash, '#/details?id=abc');
    assert.equal(warnings.length, 1);
});

test('nothing else can start playback', async () => {
    await send(REQUEST, { source: window });
    await send(REQUEST, { origin: 'http://elsewhere.test' });
    await send({ ...REQUEST, type: 'other' });
    await send(null);
    const { contentWindow } = getFrame();
    await goTo('#/home');
    window.dispatchEvent(new window.MessageEvent('message', { data: REQUEST, origin: window.location.origin, source: contentWindow }));
    await wait();

    assert.deepEqual(played, []);
    assert.equal(window.location.hash, '#/home');
});
