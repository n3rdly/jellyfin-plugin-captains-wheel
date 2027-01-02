import assert from 'node:assert/strict';
import { test } from 'node:test';

import { Kind } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/filter.js';
import { describeCount, describeFacts, describeSelection, getLinks, getPageLinks } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/text.js';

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

test('describeCount explains when the chosen genres and libraries leave nothing', () => {
    assert.equal(describeCount(0, { kind: Kind.Movie, isUnwatchedOnly: false }, true), 'No movies match your choice of genres and libraries.');
    assert.equal(describeCount(0, { kind: Kind.All, isUnwatchedOnly: true }, true), 'No unwatched titles match your choice of genres and libraries.');
    assert.equal(describeCount(2, { kind: Kind.Movie, isUnwatchedOnly: false }, true), '2 movies on the wheel');
});

test('describeSelection names what was chosen, unless it is a lot', () => {
    const describe = (genres, libraries, excludedGenres = []) => describeSelection({ genres, excludedGenres, libraries }, true);
    assert.equal(describe([], []), 'Choose genres and libraries');
    assert.equal(describeSelection({ genres: [], excludedGenres: [], libraries: [] }, false), 'Choose genres');
    assert.equal(describe(['Comedy'], []), 'Only Comedy');
    assert.equal(describe([], ['Kids']), 'Only in Kids');
    assert.equal(describe(['Comedy', 'Crime', 'Drama'], ['4K', 'Kids']), 'Only Comedy, Crime or Drama in 4K or Kids');
    assert.equal(describe(['Action', 'Comedy', 'Crime', 'Drama'], []), 'Only 4 genres');
    assert.equal(describe([], [], ['Horror']), 'Without Horror');
    assert.equal(describe(['Comedy'], ['Kids'], ['Horror', 'Crime']), 'Only Comedy in Kids, without Horror or Crime');
    assert.equal(describe([], ['Kids'], ['Action', 'Crime', 'Drama', 'Horror']), 'Only in Kids, without 4 genres');
});

// Next to the buttons that play something, for people who want to look at its page first.
test('getPageLinks leads to everything that can be played', () => {
    const first = { id: 'first', season: 1, number: 1 };
    const next = { id: 'next', season: 2, number: 5 };
    const describe = episodes => getPageLinks({ id: 'title', episodes }).map(({ id, label }) => `${id}: ${label}`);

    assert.deepEqual(describe(null), ['title: Go to this movie']);
    assert.deepEqual(describe({ first, next: null }), ['first: Go to S1 E1']);
    assert.deepEqual(describe({ first, next: first }), ['first: Go to S1 E1']);
    assert.deepEqual(describe({ first, next }), ['next: Go to S2 E5', 'first: Go to S1 E1']);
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
