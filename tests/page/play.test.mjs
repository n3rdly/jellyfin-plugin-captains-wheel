import assert from 'node:assert/strict';
import { test } from 'node:test';

import { getPlayOptions } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/play.js';

const first = { id: 'first', season: 1, number: 1, name: 'Pilot', positionTicks: 0 };
const next = { id: 'next', season: 2, number: 5, name: 'Halloween', positionTicks: 700 };

const describe = title => getPlayOptions(title).map(({ id, kind, positionTicks, label }) => `${label}: ${kind} ${id} at ${positionTicks}`);

test('getPlayOptions resumes a movie, or plays it from the beginning', () => {
    const movie = { id: 'movie', kind: 'Movie', positionTicks: 0, episodes: null };
    assert.deepEqual(describe(movie), ['Play: Movie movie at 0']);
    assert.deepEqual(describe({ ...movie, positionTicks: 500 }), ['Resume: Movie movie at 500', 'Start over: Movie movie at 0']);
});

test('getPlayOptions continues a series that was started, and always offers its first episode', () => {
    const series = { id: 'series', kind: 'Series', positionTicks: 0 };
    const describeEpisodes = episodes => describe({ ...series, episodes });
    assert.deepEqual(describeEpisodes({ first, next: null }), ['Play S1 E1: Episode first at 0']);
    assert.deepEqual(describeEpisodes({ first, next }), ['Continue S2 E5: Episode next at 700', 'Start from S1 E1: Episode first at 0']);

    const halfWatched = { ...first, positionTicks: 300 };
    assert.deepEqual(describeEpisodes({ first: halfWatched, next: halfWatched }), ['Continue S1 E1: Episode first at 300', 'Start from S1 E1: Episode first at 0']);
});
