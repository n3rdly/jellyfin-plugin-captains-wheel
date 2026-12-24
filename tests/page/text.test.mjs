import assert from 'node:assert/strict';
import { test } from 'node:test';

import { Kind } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/filter.js';
import { describeCount, describeFacts, getLinks } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/text.js';

test('describeFacts lists what is known', () => {
    const movie = { year: 1988, minutes: 124, rating: 'R', genres: ['Animation', 'Action'] };
    assert.equal(describeFacts(movie), '1988, 2 h 4 min, R, Animation, Action');
    assert.equal(describeFacts({ ...movie, minutes: 59 }), '1988, 59 min, R, Animation, Action');
    assert.equal(describeFacts({ year: null, minutes: null, rating: null, genres: [] }), '');
    assert.equal(describeFacts({ year: 1988, minutes: null, rating: '', genres: null }), '1988');
});

test('describeFacts gives the seasons of a series', () => {
    const series = { year: 2005, minutes: null, rating: 'TV-14', genres: ['Comedy'] };
    assert.equal(describeFacts({ ...series, episodes: { seasonCount: 9 } }), '2005, 9 seasons, TV-14, Comedy');
    assert.equal(describeFacts({ ...series, episodes: { seasonCount: 1 } }), '2005, 1 season, TV-14, Comedy');
    assert.equal(describeFacts({ ...series, episodes: { seasonCount: 0 } }), '2005, TV-14, Comedy');
});

test('describeCount tells what is on the wheel', () => {
    const describe = (count, kind, isUnwatchedOnly = false) => describeCount(count, { kind, isUnwatchedOnly });
    assert.match(describe(0, Kind.Movie), /^There are no movies on your wheel\. Parental controls/);
    assert.equal(describe(0, Kind.Series, true), 'There are no unwatched TV shows on your wheel.');
    assert.equal(describe(1, Kind.Movie), '1 movie on the wheel');
    assert.equal(describe(2, Kind.All), '2 titles on the wheel');
    assert.equal(describe(2, Kind.Series, true), '2 unwatched TV shows on the wheel');
});

test('getLinks offers to continue a series that was started, and always its first episode', () => {
    const first = { id: 'first', season: 1, number: 1, name: 'Pilot' };
    const next = { id: 'next', season: 2, number: 5, name: 'Halloween' };
    const getSeriesLinks = episodes => getLinks({ id: 'series', episodes }).map(({ id, label }) => `${id}: ${label}`);

    assert.deepEqual(getLinks({ id: 'movie', episodes: null }), [{ id: 'movie', label: 'Go to this movie' }]);
    assert.deepEqual(getSeriesLinks({ first, next: null }), ['first: Start from S1 E1']);
    assert.deepEqual(getSeriesLinks({ first, next }), ['next: Continue with S2 E5', 'first: Start from S1 E1']);
    assert.deepEqual(getSeriesLinks({ first, next: first }), ['first: Continue with S1 E1']);
    assert.deepEqual(getSeriesLinks({ first: { ...first, season: 0 }, next: null }), ['first: Start from Pilot']);
});
