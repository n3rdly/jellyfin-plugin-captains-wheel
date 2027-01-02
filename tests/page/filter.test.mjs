import assert from 'node:assert/strict';
import { test } from 'node:test';

import { cycleGenre, filterTitles, getOptions, Kind, parseFilter, selectOption } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/filter.js';

const NO_FILTER = { kind: Kind.All, isUnwatchedOnly: false, genres: [], excludedGenres: [], libraries: [] };

const titles = [
    { id: 'new movie', kind: 'Movie', isWatched: false, genres: ['Comedy', 'Drama'], libraries: ['Movies'] },
    { id: 'old movie', kind: 'Movie', isWatched: true, genres: ['horror '], libraries: ['Movies', '4K'] },
    { id: 'plain movie', kind: 'Movie', isWatched: false, genres: [], libraries: [] },
    { id: 'new show', kind: 'Series', isWatched: false, genres: ['Comedy', 'Reality'], libraries: ['Shows'] },
    { id: 'old show', kind: 'Series', isWatched: true, genres: ['Horror', 'horror'], libraries: ['Shows'] }
];

const filter = choice => filterTitles(titles, { ...NO_FILTER, ...choice }).map(({ id }) => id);

function describeOptions(group, choice) {
    return getOptions(titles, { ...NO_FILTER, ...choice }, group)
        .map(({ name, count, isSelected, isExcluded }) => `${isSelected ? '*' : ''}${isExcluded ? '-' : ''}${name} ${count}`);
}

test('filterTitles combines the kind with "unwatched only"', () => {
    assert.deepEqual(filter({ kind: Kind.Movie }), ['new movie', 'old movie', 'plain movie']);
    assert.deepEqual(filter({ kind: Kind.Movie, isUnwatchedOnly: true }), ['new movie', 'plain movie']);
    assert.deepEqual(filter({ kind: Kind.Series }), ['new show', 'old show']);
    assert.deepEqual(filter({ kind: Kind.Series, isUnwatchedOnly: true }), ['new show']);
    assert.deepEqual(filter({}), titles.map(({ id }) => id));
    assert.deepEqual(filter({ isUnwatchedOnly: true }), ['new movie', 'plain movie', 'new show']);
});

test('filterTitles needs one of the genres and one of the libraries', () => {
    assert.deepEqual(filter({ genres: ['Drama', 'HORROR'] }), ['new movie', 'old movie', 'old show']);
    assert.deepEqual(filter({ libraries: ['4K', 'Shows'] }), ['old movie', 'new show', 'old show']);
    assert.deepEqual(filter({ genres: ['Comedy'], libraries: ['Shows'] }), ['new show']);
    assert.deepEqual(filter({ genres: ['Drama'], libraries: ['Shows'] }), []);
    assert.deepEqual(filter({ genres: ['Horror'], isUnwatchedOnly: true }), []);
});

test('filterTitles leaves out every title with an excluded genre, whatever its other genres are', () => {
    assert.deepEqual(filter({ excludedGenres: ['HORROR'] }), ['new movie', 'plain movie', 'new show']);
    assert.deepEqual(filter({ genres: ['Comedy'], excludedGenres: ['Drama'] }), ['new show']);
    assert.deepEqual(filter({ excludedGenres: ['Drama', 'Reality'], libraries: ['Movies'] }), ['old movie']);
    assert.deepEqual(filter({ genres: ['Drama'], excludedGenres: ['Comedy'] }), []);
    assert.deepEqual(filter({ kind: Kind.Movie, excludedGenres: ['Reality'] }), ['new movie', 'old movie', 'plain movie']);
});

// Otherwise the wheel would be empty, without any option on the page that explains it.
test('filterTitles ignores names that no title of this kind has', () => {
    assert.deepEqual(filter({ kind: Kind.Movie, libraries: ['Shows'] }), ['new movie', 'old movie', 'plain movie']);
    assert.deepEqual(filter({ kind: Kind.Movie, genres: ['Reality', 'Drama'] }), ['new movie']);
    assert.deepEqual(filter({ kind: Kind.Series, genres: ['Blocked'] }), ['new show', 'old show']);
});

test('getOptions counts the titles that are left with the other choices', () => {
    assert.deepEqual(describeOptions('genres', {}), ['Comedy 2', 'Drama 1', 'Horror 2', 'Reality 1']);
    assert.deepEqual(describeOptions('genres', { kind: Kind.Movie }), ['Comedy 1', 'Drama 1', 'horror 1']);
    assert.deepEqual(describeOptions('genres', { genres: ['drama'], libraries: ['Movies'] }), ['Comedy 1', '*Drama 1', 'Horror 1', 'Reality 0']);
    assert.deepEqual(describeOptions('libraries', { genres: ['Comedy'], libraries: ['4K'] }), ['*4K 0', 'Movies 1', 'Shows 1']);
    assert.deepEqual(describeOptions('libraries', { isUnwatchedOnly: true }), ['4K 0', 'Movies 1', 'Shows 1']);
});

// The number next to an excluded genre is what would come back without excluding it.
test('getOptions does not count titles that another genre excludes', () => {
    assert.deepEqual(describeOptions('genres', { excludedGenres: ['drama'] }), ['Comedy 1', '-Drama 1', 'Horror 2', 'Reality 1']);
    assert.deepEqual(describeOptions('genres', { genres: ['Comedy'], excludedGenres: ['Drama', 'Reality'] }), ['*Comedy 0', '-Drama 1', 'Horror 2', '-Reality 1']);
    assert.deepEqual(describeOptions('genres', { excludedGenres: ['Comedy', 'Drama'] }), ['-Comedy 1', '-Drama 0', 'Horror 2', 'Reality 0']);
    assert.deepEqual(describeOptions('libraries', { excludedGenres: ['Horror'] }), ['4K 0', 'Movies 1', 'Shows 1']);
});

test('cycleGenre selects a genre, then excludes it, then does neither', () => {
    const selected = cycleGenre({ ...NO_FILTER, genres: ['Comedy'] }, 'Horror');
    assert.deepEqual(selected, { ...NO_FILTER, genres: ['Comedy', 'Horror'] });
    const excluded = cycleGenre(selected, 'horror');
    assert.deepEqual(excluded, { ...NO_FILTER, genres: ['Comedy'], excludedGenres: ['horror'] });
    assert.deepEqual(cycleGenre(excluded, 'Horror'), { ...NO_FILTER, genres: ['Comedy'] });
});

test('selectOption adds a name once and removes any spelling of it', () => {
    const chosen = selectOption(NO_FILTER, 'genres', 'Horror', true);
    assert.deepEqual(chosen, { ...NO_FILTER, genres: ['Horror'] });
    assert.deepEqual(selectOption(chosen, 'genres', 'horror', true).genres, ['horror']);
    assert.deepEqual(selectOption(chosen, 'genres', 'horror', false), NO_FILTER);
    assert.deepEqual(NO_FILTER.genres, []);
});

test('parseFilter reads what the page stored, and replaces anything else', t => {
    t.mock.method(console, 'warn', () => {});
    const stored = { kind: Kind.Series, isUnwatchedOnly: true, genres: ['Comedy'], excludedGenres: ['Horror'], libraries: ['Shows'] };
    assert.deepEqual(parseFilter(JSON.stringify(stored)), stored);

    // From before version 1.7
    assert.deepEqual(parseFilter('{"kind":"All","isUnwatchedOnly":true}'), { ...NO_FILTER, isUnwatchedOnly: true });

    // From version 1.7, which could not exclude genres
    assert.deepEqual(parseFilter('{"kind":"All","isUnwatchedOnly":false,"genres":["Comedy"],"libraries":[]}'), { ...NO_FILTER, genres: ['Comedy'] });

    const standard = { ...NO_FILTER, kind: Kind.Movie };
    for (const json of [null, '', 'damaged', '[]', '5', '{"kind":"Audio","isUnwatchedOnly":"yes"}', '{"kind":"toString"}', '{"genres":"Comedy","excludedGenres":"Horror","libraries":[1,null,{}]}']) {
        assert.deepEqual(parseFilter(json), standard, String(json));
    }
});
