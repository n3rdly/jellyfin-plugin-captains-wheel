// Playing the winner right away. The player is a part of Jellyfin's web client, so this page has to ask
// home.js to start it.

import { describeEpisode } from './text.js';

const PLAY_MESSAGE = 'captains-wheel-play'; // must match home.js

// The most likely one comes first.
export function getPlayOptions({ id, kind, positionTicks, episodes }) {
    if (!episodes) {
        const fromStart = { id, kind, positionTicks: 0 };
        if (!positionTicks) return [{ ...fromStart, label: 'Play' }];
        return [{ id, kind, positionTicks, label: 'Resume' }, { ...fromStart, label: 'Start over' }];
    }

    const { first, next } = episodes;
    const fromStart = { id: first.id, kind: 'Episode', positionTicks: 0 };
    if (!next) return [{ ...fromStart, label: `Play ${describeEpisode(first)}` }];
    return [
        { id: next.id, kind: 'Episode', positionTicks: next.positionTicks, label: `Continue ${describeEpisode(next)}` },
        { ...fromStart, label: `Start from ${describeEpisode(first)}` }
    ];
}

export function requestPlayback(jellyfinWindow, { id, kind, positionTicks }) {
    jellyfinWindow.postMessage({ type: PLAY_MESSAGE, id, kind, positionTicks }, window.location.origin);
}
