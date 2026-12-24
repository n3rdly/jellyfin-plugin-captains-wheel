import { Kind } from './filter.js';

const NOUNS = {
    [Kind.Movie]: ['movie', 'movies'],
    [Kind.Series]: ['TV show', 'TV shows'],
    [Kind.All]: ['title', 'titles']
};

/** Describes how much is on the wheel, for example "12 unwatched TV shows on the wheel". */
export function describeCount(count, { kind, isUnwatchedOnly }) {
    const [singular, plural] = NOUNS[kind];
    if (count === 0) {
        return isUnwatchedOnly ?
            `There are no unwatched ${plural} on your wheel.` :
            `There are no ${plural} on your wheel. Parental controls may have turned them off, or this account can't see any.`;
    }
    return `${count.toLocaleString()} ${isUnwatchedOnly ? 'unwatched ' : ''}${count === 1 ? singular : plural} on the wheel`;
}

/** Describes a title, for example "1988, 2 h 4 min, R, Animation" or "2005, 9 seasons, TV-14, Comedy". */
export function describeFacts({ year, minutes, rating, genres, episodes }) {
    const length = episodes ? describeSeasons(episodes.seasonCount) : minutes && describeDuration(minutes);
    return [year, length, rating, ...(genres ?? [])].filter(Boolean).join(', ');
}

function describeDuration(minutes) {
    return minutes >= 60 ? `${Math.floor(minutes / 60)} h ${minutes % 60} min` : `${minutes} min`;
}

function describeSeasons(count) {
    if (!count) return null; // only specials
    return count === 1 ? '1 season' : `${count} seasons`;
}

/**
 * Gets the links to show for a title. For a series they lead to an episode: the one to continue with if
 * the account has started it, and the first one.
 */
export function getLinks({ id, episodes }) {
    if (!episodes) return [{ id, label: 'Go to this movie' }];

    const { first, next } = episodes;
    const links = [];
    if (next) {
        links.push({ id: next.id, label: `Continue with ${describeEpisode(next)}` });
    }
    // Jellyfin offers to continue a half-watched episode or to play it from the beginning.
    if (next?.id !== first.id) {
        links.push({ id: first.id, label: `Start from ${describeEpisode(first)}` });
    }
    return links;
}

function describeEpisode({ season, number, name }) {
    return season && number ? `S${season} E${number}` : name || 'an episode without a number';
}
