import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { afterEach, beforeEach, test } from 'node:test';

import { JSDOM } from 'jsdom';

import { FilterForm } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/filterform.js';

const html = await readFile(new URL('../../Jellyfin.Plugin.CaptainsWheel/Resources/page/index.html', import.meta.url), 'utf8');

const titles = [
    { kind: 'Movie', isWatched: false, genres: ['Comedy', '<b>Drama</b>'], libraries: ['Movies'] },
    { kind: 'Movie', isWatched: true, genres: ['Horror'], libraries: ['4K'] },
    { kind: 'Series', isWatched: false, genres: ['Reality'], libraries: ['Shows'] }
];

let window;
let element;
let changes;
let form;

beforeEach(() => {
    ({ window } = new JSDOM(html));
    globalThis.document = window.document;
    element = window.document.querySelector('#filter');
    element.hidden = false; // as the page does once the titles are loaded
    createForm({ kind: 'Movie', isUnwatchedOnly: false, genres: [], libraries: [] });
});

afterEach(() => {
    delete globalThis.document;
});

function createForm(filter) {
    changes = [];
    form = new FilterForm(element, filter, newFilter => {
        changes.push(newFilter);
        form.showOptions(titles);
    });
    form.showOptions(titles);
}

const getOptions = group => [...element.querySelectorAll(`#${group} label`)]
    .map(label => `${label.querySelector('input').checked ? '*' : ''}${label.textContent}`);
const click = selector => element.querySelector(selector).click();
const summary = () => element.querySelector('summary').textContent;

test('the form shows the stored filter', () => {
    createForm({ kind: 'All', isUnwatchedOnly: true, genres: ['Comedy'], libraries: [] });

    assert.equal(element.querySelector('#kinds input:checked').value, 'All');
    assert.ok(element.querySelector('#unwatched').checked);
    assert.deepEqual(getOptions('genres'), ['<b>Drama</b> 1', '*Comedy 1', 'Horror 0', 'Reality 1']);
    assert.equal(summary(), 'Only Comedy');
});

test('every control changes only its own part of the filter', () => {
    click('#kinds input[value="All"]');
    click('#unwatched');
    click('#genres input[value="Horror"]');
    click('#genres input[value="Comedy"]');
    click('#genres input[value="Horror"]');
    click('#libraries input[value="Shows"]');

    assert.equal(changes.length, 6);
    assert.deepEqual(form.filter, { kind: 'All', isUnwatchedOnly: true, genres: ['Comedy'], libraries: ['Shows'] });
    assert.equal(changes.at(-1), form.filter);
    assert.equal(summary(), 'Only Comedy in Shows');
});

test('clearing the choices keeps the kind and "unwatched only"', () => {
    createForm({ kind: 'Movie', isUnwatchedOnly: true, genres: ['Comedy'], libraries: ['4K'] });
    assert.equal(element.querySelector('#clear').hidden, false);

    click('#clear');

    assert.deepEqual(form.filter, { kind: 'Movie', isUnwatchedOnly: true, genres: [], libraries: [] });
    assert.equal(element.querySelector('#clear').hidden, true);
    assert.equal(window.document.activeElement, element.querySelector('summary'));
});

// They come back with TV shows, but until then nobody could see why they do not apply.
test('choices that do not fit the kind are kept, but not shown', () => {
    createForm({ kind: 'Movie', isUnwatchedOnly: false, genres: [], libraries: ['Shows'] });
    assert.deepEqual(getOptions('libraries'), ['4K 1', 'Movies 1']);
    assert.equal(summary(), 'Choose genres and libraries');

    click('#kinds input[value="All"]');

    assert.deepEqual(getOptions('libraries'), ['4K 1', 'Movies 1', '*Shows 1']);
});

test('the option with the keyboard focus stays while its title counts change', () => {
    const option = element.querySelector('#genres input[value="Horror"]');
    option.focus();
    click('#libraries input[value="Movies"]');

    assert.equal(window.document.activeElement, option);
    assert.deepEqual(getOptions('genres'), ['<b>Drama</b> 1', 'Comedy 1', 'Horror 0']);
});

test('groups without a choice are hidden', () => {
    const isHidden = selector => element.querySelector(selector).hidden;
    form.showOptions(titles.slice(0, 1));
    assert.deepEqual(['#genres', '#libraries', 'details'].map(isHidden), [false, true, false]);
    assert.equal(summary(), 'Choose genres');

    form.showOptions([{ ...titles[0], genres: [] }]);
    assert.deepEqual(['#genres', '#libraries', 'details'].map(isHidden), [true, true, true]);
});

test('collapsing hides the options, but not what was chosen', () => {
    click('#genres input[value="Horror"]');
    element.querySelector('details').open = true;

    form.collapse();

    assert.equal(element.querySelector('details').open, false);
    assert.equal(summary(), 'Only Horror');
});
