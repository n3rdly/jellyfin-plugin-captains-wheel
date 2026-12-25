// What people choose to have on the wheel. This is only a preference: the server decides what an
// account may see, and never sends anything else.

// Jellyfin's own names
export const Kind = {
    Movie: 'Movie',
    Series: 'Series',
    All: 'All'
};

export const GROUPS = ['genres', 'libraries'];

const DEFAULT_FILTER = { kind: Kind.Movie, isUnwatchedOnly: false, genres: [], libraries: [] };

// Of the chosen genres a title needs only one, and the same goes for libraries.
export function filterTitles(titles, filter) {
    const selection = getSelection(titles, filter);
    return titles.filter(title => matchesKindAndWatched(title, filter) && GROUPS.every(group => matchesGroup(title, selection, group)));
}

// Returns { name, count, isSelected } for each name. The count takes the other choices into account.
export function getOptions(titles, filter, group) {
    const selection = getSelection(titles, filter);
    const otherGroups = GROUPS.filter(other => other !== group);
    const counts = new Map();
    for (const title of titles) {
        if (!matchesKindAndWatched(title, filter) || !otherGroups.every(other => matchesGroup(title, selection, other))) continue;
        for (const key of getKeys(title[group])) {
            counts.set(key, (counts.get(key) ?? 0) + 1);
        }
    }

    return Array.from(getNames(titles, filter, group), ([key, name]) => ({
        name,
        count: counts.get(key) ?? 0,
        isSelected: selection[group].has(key)
    })).sort((a, b) => a.name.localeCompare(b.name));
}

export function selectOption(filter, group, name, isSelected) {
    const others = filter[group].filter(other => toKey(other) !== toKey(name));
    return { ...filter, [group]: isSelected ? [...others, name] : others };
}

export function parseFilter(json) {
    try {
        const { kind, isUnwatchedOnly, genres, libraries } = JSON.parse(json) ?? {};
        return {
            kind: Object.values(Kind).includes(kind) ? kind : DEFAULT_FILTER.kind,
            isUnwatchedOnly: isUnwatchedOnly === true,
            genres: getStrings(genres),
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
