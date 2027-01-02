import { Kind } from './filter.js';

const NOUNS = {
    [Kind.Movie]: ['movie', 'movies'],
    [Kind.Series]: ['TV show', 'TV shows'],
    [Kind.All]: ['title', 'titles']
};

// With more names than this, only their number is shown.
const MAX_LISTED_NAMES = 3;

// "12 unwatched TV shows on the wheel". It's narrowed if genres or libraries keep titles off the wheel.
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

// "Only Comedy or Drama in Kids, without Horror"
export function describeSelection({ genres, excludedGenres, libraries }, canChooseLibrary) {
    const excluded = excludedGenres.length ? describeNames(excludedGenres, 'genres') : null;
    if (!genres.length && !libraries.length) {
        if (excluded) return `Without ${excluded}`;
        return canChooseLibrary ? 'Choose genres and libraries' : 'Choose genres';
    }

    const parts = [];
    if (genres.length) {
        parts.push(describeNames(genres, 'genres'));
    }
    if (libraries.length) {
        parts.push(`in ${describeNames(libraries, 'libraries')}`);
    }
    return `Only ${parts.join(' ')}${excluded ? `, without ${excluded}` : ''}`;
}

function describeNames(names, noun) {
    if (names.length > MAX_LISTED_NAMES) return `${names.length} ${noun}`;
    return names.length > 1 ? `${names.slice(0, -1).join(', ')} or ${names.at(-1)}` : names[0];
}

// "1988, 2 h 4 min, R, Animation" or "2005, 9 seasons, TV-14, Comedy"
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

export function getPageLinks({ id, episodes }) {
    if (!episodes) return [{ id, label: 'Go to this movie' }];

    const { first, next } = episodes;
    const choices = next && next.id !== first.id ? [next, first] : [first];
    return choices.map(episode => ({ id: episode.id, label: `Go to ${describeEpisode(episode)}` }));
}

// For pages that can't play anything. A series gets the episode to continue with, and the first one.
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

// "S2 E3"
export function describeEpisode({ season, number, name }) {
    return season && number ? `S${season} E${number}` : name || 'an episode without a number';
}
