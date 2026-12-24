import assert from 'node:assert/strict';
import { test } from 'node:test';

import { filterTitles, Kind, parseFilter } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/filter.js';

const titles = [
    { id: 'new movie', kind: 'Movie', isWatched: false },
    { id: 'old movie', kind: 'Movie', isWatched: true },
    { id: 'new show', kind: 'Series', isWatched: false },
    { id: 'old show', kind: 'Series', isWatched: true }
];

test('filterTitles combines the kind with "unwatched only"', () => {
    const filter = (kind, isUnwatchedOnly) => filterTitles(titles, { kind, isUnwatchedOnly }).map(({ id }) => id);
    assert.deepEqual(filter(Kind.Movie, false), ['new movie', 'old movie']);
    assert.deepEqual(filter(Kind.Movie, true), ['new movie']);
    assert.deepEqual(filter(Kind.Series, false), ['new show', 'old show']);
    assert.deepEqual(filter(Kind.Series, true), ['new show']);
    assert.deepEqual(filter(Kind.All, false), ['new movie', 'old movie', 'new show', 'old show']);
    assert.deepEqual(filter(Kind.All, true), ['new movie', 'new show']);
});

test('parseFilter reads what the page stored, and replaces anything else', t => {
    t.mock.method(console, 'warn', () => {});
    const stored = { kind: Kind.Series, isUnwatchedOnly: true };
    assert.deepEqual(parseFilter(JSON.stringify(stored)), stored);

    const standard = { kind: Kind.Movie, isUnwatchedOnly: false };
    for (const json of [null, '', 'damaged', '[]', '5', '{"kind":"Audio","isUnwatchedOnly":"yes"}', '{"kind":"toString"}']) {
        assert.deepEqual(parseFilter(json), standard, String(json));
    }
});
