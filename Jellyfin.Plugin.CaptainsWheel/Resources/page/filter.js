// What people choose to have on the wheel. This is only a preference: the server decides what an
// account may see, and never sends anything else.

/** The choices, named as Jellyfin names the kinds of items. */
export const Kind = {
    Movie: 'Movie',
    Series: 'Series',
    All: 'All'
};

const DEFAULT_FILTER = { kind: Kind.Movie, isUnwatchedOnly: false };

export function filterTitles(titles, { kind, isUnwatchedOnly }) {
    return titles.filter(title => (kind === Kind.All || title.kind === kind) && !(isUnwatchedOnly && title.isWatched));
}

/** Reads a filter that was stored as JSON. Anything invalid is replaced by the default. */
export function parseFilter(json) {
    try {
        const { kind, isUnwatchedOnly } = JSON.parse(json) ?? {};
        return {
            kind: Object.values(Kind).includes(kind) ? kind : DEFAULT_FILTER.kind,
            isUnwatchedOnly: isUnwatchedOnly === true
        };
    } catch (err) {
        console.warn('[CaptainsWheel] the stored filter is damaged', err);
        return { ...DEFAULT_FILTER };
    }
}
