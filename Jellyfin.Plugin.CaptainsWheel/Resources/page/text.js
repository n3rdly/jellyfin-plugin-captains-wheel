import { Kind } from './filter.js';

const NOUNS = {
    [Kind.Movie]: ['movie', 'movies'],
    [Kind.Series]: ['TV show', 'TV shows'],
    [Kind.All]: ['title', 'titles']
};

// With more names than this, only their number is shown.
const MAX_LISTED_NAMES = 3;

/**
 * Describes how much is on the wheel, for example "12 unwatched TV shows on the wheel".
 * @param {number} count
 * @param {object} filter
 * @param {boolean} [isNarrowed] Whether the chosen genres and libraries keep titles off the wheel.
 */
export function describeCount(count, { kind, isUnwatchedOnly }, isNarrowed = false) {
    const [singular, plural] = NOUNS[kind];
    if (count === 0) {
        if (isNarrowed) return `No ${isUnwatchedOnly ? 'unwatched ' : ''}${plural} match your choice of genres and libraries.`;
        return isUnwatchedOnly ?
            `There are no unwatched ${plural} on your wheel.` :
            `There are no ${plural} on your wheel. Parental controls may have turned them off, or this account can't see any.`;
    }
    return `${count.toLocaleString()} ${isUnwatchedOnly ? 'unwatched ' : ''}${count === 1 ? singular : plural} on the wheel`;
}

/** Describes the chosen genres and libraries, for example "Only Comedy or Drama in Kids". */
export function describeSelection({ genres, libraries }, canChooseLibrary) {
    if (!genres.length && !libraries.length) return canChooseLibrary ? 'Choose genres and libraries' : 'Choose genres';

    const parts = [];
    if (genres.length) {
        parts.push(describeNames(genres, 'genres'));
    }
    if (libraries.length) {
        parts.push(`in ${describeNames(libraries, 'libraries')}`);
    }
    return `Only ${parts.join(' ')}`;
}

function describeNames(names, noun) {
    if (names.length > MAX_LISTED_NAMES) return `${names.length} ${noun}`;
    return names.length > 1 ? `${names.slice(0, -1).join(', ')} or ${names.at(-1)}` : names[0];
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

/** Gets the links to the pages of a movie, or of the episodes that a series can be started with. */
export function getPageLinks({ id, episodes }) {
    if (!episodes) return [{ id, label: 'Go to this movie' }];

    const { first, next } = episodes;
    const choices = next && next.id !== first.id ? [next, first] : [first];
    return choices.map(episode => ({ id: episode.id, label: `Go to ${describeEpisode(episode)}` }));
}

/**
 * Gets the links to show for a title where it cannot be played right away. For a series they lead to an episode: the one to continue with if
 * the account has started it, and the first one.
 */
export function getLinks(title) {
    if (!title.episodes) return getPageLinks(title);

    const { first, next } = title.episodes;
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

/** Describes an episode, for example "S2 E3". */
export function describeEpisode({ season, number, name }) {
    return season && number ? `S${season} E${number}` : name || 'an episode without a number';
}
