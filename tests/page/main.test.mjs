import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { test } from 'node:test';

import { JSDOM } from 'jsdom';

const html = await readFile(new URL('../../Jellyfin.Plugin.CaptainsWheel/Resources/page/index.html', import.meta.url), 'utf8');

const MINUTE = 60 * 1000;
const createTitle = id => ({ id, kind: 'Movie', name: `Movie ${id}`, genres: [], libraries: [], isWatched: false });

let currentTime = Date.now();
let titles = [createTitle('a'), createTitle('b')];
let requests = [];
let blockedIds = [];
let beforeResponse = () => {}; // may return a promise, to make a request take longer

const { window } = new JSDOM(html, { url: 'http://jellyfin.test/CaptainsWheel', pretendToBeVisual: true });
const { document } = window;
const byId = id => document.getElementById(id);

// What jsdom doesn't have. Motion is reduced, so the wheel stops at once.
window.HTMLCanvasElement.prototype.getContext = () => new Proxy({}, {
    get: (_, name) => name === 'measureText' ? () => ({ width: 10 }) : () => {},
    set: () => true
});
document.fonts = { load: async () => [] };
Date.now = () => currentTime;
Object.assign(globalThis, {
    window,
    document,
    localStorage: window.localStorage,
    devicePixelRatio: 1,
    matchMedia: () => ({ matches: true }),
    requestAnimationFrame: callback => setImmediate(callback, performance.now()),
    ResizeObserver: class {
        observe() {}
    },
    fetch: async path => {
        if (path === 'System/Info/Public') return Response.json({ Id: 'server' });
        if (path === 'Users/Me') return Response.json({ Name: 'child' });

        requests.push(path);
        await beforeResponse(path);
        if (path === 'CaptainsWheel/Titles') return Response.json(titles);

        const title = titles.find(({ id }) => path === `CaptainsWheel/Titles/${id}`);
        return title && !blockedIds.includes(title.id) ? Response.json(title) : new Response(null, { status: 404 });
    }
});
window.localStorage.setItem('jellyfin_credentials', JSON.stringify({ Servers: [{ Id: 'server', AccessToken: 'token' }] }));

async function waitUntil(isDone) {
    for (let i = 0; i < 400; i++) {
        if (isDone()) return;
        await new Promise(resolve => setTimeout(resolve, 5));
    }
    assert.fail('this takes too long');
}

const canSpin = () => !byId('spin').disabled;

async function spin() {
    requests = [];
    byId('spin').click();
    await waitUntil(canSpin);
    return requests;
}

const getWinner = () => byId('result').hidden ? null : byId('result-title').textContent;
const isForList = path => path === 'CaptainsWheel/Titles';

// The page is a single script that runs once, so each test continues where the last one stopped.
await import('../../Jellyfin.Plugin.CaptainsWheel/Resources/page/main.js');
await waitUntil(canSpin);

test('spinning only asks for the winner if the titles are recent', async () => {
    assert.deepEqual(requests, ['CaptainsWheel/Titles']);

    for (let i = 0; i < 3; i++) {
        const [path, ...others] = await spin();
        assert.match(path, /^CaptainsWheel\/Titles\/[ab]$/);
        assert.deepEqual(others, []);
        assert.equal(getWinner(), `Movie ${path.at(-1)}`);
    }
});

test('spinning loads titles that are not recent, and only once', async () => {
    currentTime += 6 * MINUTE;
    titles = [createTitle('c')];

    assert.deepEqual(await spin(), ['CaptainsWheel/Titles', 'CaptainsWheel/Titles/c']);
    assert.equal(getWinner(), 'Movie c');
    assert.deepEqual(await spin(), ['CaptainsWheel/Titles/c']);
});

test('a winner that was blocked is never shown, and the other titles are loaded again', async () => {
    blockedIds = ['c'];
    titles = [createTitle('d')];

    assert.deepEqual(await spin(), ['CaptainsWheel/Titles/c', 'CaptainsWheel/Titles', 'CaptainsWheel/Titles/d']);
    assert.equal(getWinner(), 'Movie d');
});

test('titles that arrive during a spin do not change the wheel until the next one', async () => {
    const list = Promise.withResolvers();
    const winner = Promise.withResolvers();
    beforeResponse = path => isForList(path) ? list.promise : winner.promise;
    titles = [createTitle('d'), createTitle('e')];
    requests = [];

    document.dispatchEvent(new window.Event('visibilitychange')); // somebody returns to the tab
    byId('spin').click();
    await waitUntil(() => requests.length === 2);
    list.resolve();
    await new Promise(resolve => setTimeout(resolve, 50));
    assert.doesNotMatch(byId('subtitle').textContent, /^2 movies /);

    winner.resolve();
    await waitUntil(canSpin);
    assert.equal(getWinner(), 'Movie d');

    beforeResponse = () => {};
    assert.ok(isForList((await spin())[0]));
});
