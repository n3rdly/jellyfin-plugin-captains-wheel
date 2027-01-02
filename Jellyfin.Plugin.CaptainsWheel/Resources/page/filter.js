// What people choose to have on the wheel. This is only a preference: the server decides what an
// account may see, and never sends anything else.

// Jellyfin's own names
export const Kind = {
    Movie: 'Movie',
    Series: 'Series',
    All: 'All'
};

export const GROUPS = ['genres', 'libraries'];

export const NO_CHOICES = { genres: [], excludedGenres: [], libraries: [] };

const DEFAULT_FILTER = { kind: Kind.Movie, isUnwatchedOnly: false, ...NO_CHOICES };

// Of the chosen genres a title needs only one, and the same goes for libraries. A single excluded genre
// is enough to leave it out.
export function filterTitles(titles, filter) {
    const selection = getSelection(titles, filter);
    const excluded = getKeys(filter.excludedGenres);
    return titles.filter(title => matchesKindAndWatched(title, filter)
        && GROUPS.every(group => matchesGroup(title, selection, group))
        && !hasExcludedGenre(title, excluded));
}

// Returns { name, count, isSelected, isExcluded } for each name. The count takes the other choices into account.
export function getOptions(titles, filter, group) {
    const selection = getSelection(titles, filter);
    const excluded = getKeys(filter.excludedGenres);
    const otherGroups = GROUPS.filter(other => other !== group);
    const counts = new Map();
    for (const title of titles) {
        if (!matchesKindAndWatched(title, filter) || !otherGroups.every(other => matchesGroup(title, selection, other))) continue;
        for (const key of getKeys(title[group])) {
            // An excluded genre counts the titles that only this genre leaves out.
            if (hasExcludedGenre(title, excluded, group === 'genres' ? key : null)) continue;
            counts.set(key, (counts.get(key) ?? 0) + 1);
        }
    }

    return Array.from(getNames(titles, filter, group), ([key, name]) => ({
        name,
        count: counts.get(key) ?? 0,
        isSelected: selection[group].has(key),
        isExcluded: group === 'genres' && excluded.has(key)
    })).sort((a, b) => a.name.localeCompare(b.name));
}

export function selectOption(filter, group, name, isSelected) {
    const others = filter[group].filter(other => toKey(other) !== toKey(name));
    return { ...filter, [group]: isSelected ? [...others, name] : others };
}

// Neither, then selected, then excluded
export function cycleGenre(filter, name) {
    const has = group => getKeys(filter[group]).has(toKey(name));
    const isSelected = has('genres');
    const changed = selectOption(filter, 'genres', name, !isSelected && !has('excludedGenres'));
    return selectOption(changed, 'excludedGenres', name, isSelected);
}

export function parseFilter(json) {
    try {
        const { kind, isUnwatchedOnly, genres, excludedGenres, libraries } = JSON.parse(json) ?? {};
        return {
            kind: Object.values(Kind).includes(kind) ? kind : DEFAULT_FILTER.kind,
            isUnwatchedOnly: isUnwatchedOnly === true,
            genres: getStrings(genres),
            excludedGenres: getStrings(excludedGenres),
            libraries: getStrings(libraries)
        };
    } catch (err) {
        console.warn('[CaptainsWheel] the stored filter is damaged', err);
        return { ...DEFAULT_FILTER };
    }
}

function getStrings(value) {
    return Array.isArray(value) ? value.filter(item => typeof item === 'string') : [];
}

function matchesKind(title, { kind }) {
    return kind === Kind.All || title.kind === kind;
}

function matchesKindAndWatched(title, filter) {
    return matchesKind(title, filter) && !(filter.isUnwatchedOnly && title.isWatched);
}

function matchesGroup(title, selection, group) {
    return !selection[group].size || title[group].some(name => selection[group].has(toKey(name)));
}

function hasExcludedGenre(title, excluded, ignoredKey = null) {
    return title.genres.map(toKey).some(key => key !== ignoredKey && excluded.has(key));
}

// Names that no title has are ignored. Otherwise a library of TV shows would leave no movies on the
// wheel, and so would a genre that has been blocked since it was chosen.
function getSelection(titles, filter) {
    return Object.fromEntries(GROUPS.map(group => {
        const names = getNames(titles, filter, group);
        return [group, new Set(filter[group].map(toKey).filter(key => names.has(key)))];
    }));
}

function getNames(titles, filter, group) {
    const names = new Map();
    for (const title of titles) {
        if (!matchesKind(title, filter)) continue;
        for (const name of title[group].map(text => text.trim())) {
            const key = toKey(name);
            // The titles are in random order, but the spelling should not change every time.
            if (!names.has(key) || name < names.get(key)) {
                names.set(key, name);
            }
        }
    }
    return names;
}

function getKeys(names) {
    return new Set(names.map(toKey));
}

// Genres from different sources can differ in case. The parental controls ignore that as well.
function toKey(name) {
    return name.trim().toLowerCase();
}
