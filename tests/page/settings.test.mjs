import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { afterEach, beforeEach, test } from 'node:test';

import { JSDOM } from 'jsdom';

import createSettingsPage, { describeEntry, getBlockedNames } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/dashboard/settings.js';

const html = await readFile(new URL('../../Jellyfin.Plugin.CaptainsWheel/Resources/dashboard/settings.html', import.meta.url), 'utf8');
const entry = { name: 'Horror', titleCount: 12, isBlocked: false, isBlockedForEveryone: false };

let requests;
let messages;
let failingRequests; // for example ['PUT Restrictions']
let restrictions; // by path
let isDiscardConfirmed;
let page;

// Stands in for the globals of Jellyfin's web client.
beforeEach(() => {
    requests = [];
    messages = [];
    failingRequests = [];
    isDiscardConfirmed = false;
    restrictions = {
        'Restrictions': { genres: [entry, { ...entry, name: '<b>Drama</b>' }], ratings: [], wheelCount: 24, titleCount: 24 },
        'Restrictions/child': {
            genres: [entry, { ...entry, name: 'Crime', isBlocked: true, isBlockedForEveryone: true }],
            ratings: [],
            wheelCount: 12,
            titleCount: 24
        }
    };

    const { window } = new JSDOM(html);
    page = window.document.querySelector('#CaptainsWheelPage');
    globalThis.document = window.document;
    globalThis.Option = window.Option;
    globalThis.ApiClient = {
        getUrl: path => path.replace('CaptainsWheel/', ''),
        ajax: async ({ type, url, data }) => {
            requests.push({ type, url, body: data && JSON.parse(data) });
            if (failingRequests.includes(`${type} ${url}`)) throw new Error('This request was meant to fail');
            return url === 'Settings' ? { isTileEnabled: true, accounts: [{ id: 'child', name: 'Child' }] } : structuredClone(restrictions[url]);
        }
    };
    globalThis.Dashboard = {
        alert: ({ message }) => messages.push(message),
        confirm: (message, title, callback) => callback(isDiscardConfirmed),
        hideLoadingMsg() {},
        processPluginConfigurationUpdateResult: () => messages.push('Saved'),
        showLoadingMsg() {}
    };
    createSettingsPage(page);
});

afterEach(() => {
    for (const name of ['document', 'Option', 'ApiClient', 'Dashboard']) {
        delete globalThis[name];
    }
});

const find = id => page.querySelector('#CaptainsWheel' + id);
const isShown = () => !find('Form').classList.contains('hide');
const getCheckboxes = () => [...find('Genres').querySelectorAll('input')];
const getSaves = () => requests.filter(({ type }) => type === 'PUT');

/** Sends an event, and waits until the page has dealt with it. */
async function send(element, name) {
    element.dispatchEvent(new element.ownerDocument.defaultView.Event(name, { cancelable: true }));
    await new Promise(resolve => setTimeout(resolve));
    assert.equal(find('Fields').disabled, false);
}

async function toggle(checkbox) {
    checkbox.checked = !checkbox.checked;
    await send(checkbox, 'change');
}

async function chooseAccount(id) {
    find('Account').value = id;
    await send(find('Account'), 'change');
}

test('getBlockedNames keeps what an account blocks itself, whatever is blocked for everyone', () => {
    assert.deepEqual(getBlockedNames([
        entry,
        { ...entry, name: 'Drama', isBlocked: true },
        { ...entry, name: 'Crime', isBlocked: true, isBlockedForEveryone: true },
        { ...entry, name: 'Comedy', isBlockedForEveryone: true },
        { ...entry, name: '', isBlocked: true }
    ]), ['Drama', 'Crime', '']);
});

test('describeEntry tells why a genre cannot be changed', () => {
    assert.equal(describeEntry(entry, 'No genre listed'), 'Horror (12)');
    assert.equal(describeEntry({ ...entry, name: '' }, 'No genre listed'), 'No genre listed (12)');
    assert.equal(describeEntry({ ...entry, isBlockedForEveryone: true }, 'No genre listed'), 'Horror (off for everyone)');
});

test('the page shows the settings for everyone first, and names only as text', async () => {
    assert.equal(isShown(), false);
    await send(page, 'viewshow');

    assert.equal(isShown(), true);
    assert.equal(find('Tile').checked, true);
    assert.deepEqual([...find('Account').options].map(({ text }) => text), ['Everyone', 'Child']);
    assert.deepEqual([...find('Genres').children].map(({ textContent }) => textContent), ['Horror (12)', '<b>Drama</b> (12)']);
    assert.equal(find('Genres').querySelector('b'), null);
});

// Saving an empty form would lift all restrictions.
for (const request of ['GET Settings', 'GET Restrictions']) {
    test(`the form stays hidden if "${request}" fails`, async t => {
        t.mock.method(console, 'error', () => {});
        failingRequests = [request];
        await send(page, 'viewshow');

        assert.equal(isShown(), false);
        assert.equal(messages.length, 1);
    });
}

test('saving an account sends its own restrictions, and the tile only if it changed', async () => {
    await send(page, 'viewshow');
    await chooseAccount('child');
    const [horror, crime] = getCheckboxes();
    assert.deepEqual([horror.checked, horror.disabled, crime.checked, crime.disabled], [true, false, false, true]);

    await toggle(horror);
    await send(find('Form'), 'submit');
    assert.deepEqual(getSaves(), [
        { type: 'PUT', url: 'Restrictions/child', body: { blockedGenres: ['Horror', 'Crime'], blockedRatings: [] } }
    ]);

    await toggle(find('Tile'));
    await send(find('Form'), 'submit');
    assert.deepEqual(getSaves().at(-1), { type: 'PUT', url: 'HomeScreenTile', body: { enabled: false } });
    assert.deepEqual(messages, ['Saved', 'Saved']);
});

test('changes that could not be saved stay on the page', async t => {
    t.mock.method(console, 'error', () => {});
    await send(page, 'viewshow');
    await toggle(getCheckboxes()[0]);
    failingRequests = ['PUT Restrictions'];
    await send(find('Form'), 'submit');

    assert.equal(getCheckboxes()[0].checked, false);
    assert.equal(find('Count').textContent, 'You have unsaved changes.');
    assert.match(messages.join(), /^Not everything was saved/);
});

test('changing the account asks before it discards changes', async () => {
    await send(page, 'viewshow');
    await toggle(getCheckboxes()[0]);

    await chooseAccount('child');
    assert.equal(find('Account').value, '');
    assert.equal(getCheckboxes()[0].checked, false);

    isDiscardConfirmed = true;
    await chooseAccount('child');
    assert.equal(find('Account').value, 'child');
    assert.equal(getCheckboxes()[0].checked, true);
    assert.deepEqual(getSaves(), []);
});

// Otherwise the next save would go to an account whose settings are not the ones on the page.
test('the account stays the same if the other one cannot be loaded', async t => {
    t.mock.method(console, 'error', () => {});
    await send(page, 'viewshow');
    failingRequests = ['GET Restrictions/child'];
    await chooseAccount('child');
    assert.equal(find('Account').value, '');

    await send(find('Form'), 'submit');
    assert.equal(getSaves()[0].url, 'Restrictions');
});
