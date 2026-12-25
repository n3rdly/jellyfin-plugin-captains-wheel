const UINT32_RANGE = 2 ** 32;

// Math.random() doesn't guarantee an even distribution, and every movie should have the same chance.
export function randomBelow(max) {
    if (!Number.isInteger(max) || max < 1 || max > UINT32_RANGE) {
        throw new RangeError(`Expected an integer from 1 to 2^32, but got ${max}`);
    }

    // The range is rarely a multiple of the maximum, so the modulo would favor small results.
    // Values from the incomplete last multiple are discarded to prevent that.
    const limit = Math.floor(UINT32_RANGE / max) * max;
    const values = new Uint32Array(1);
    do {
        crypto.getRandomValues(values);
    } while (values[0] >= limit);
    return values[0] % max;
}

// Fisher-Yates, in place
export function shuffle(items) {
    for (let i = items.length - 1; i > 0; i--) {
        const j = randomBelow(i + 1);
        [items[i], items[j]] = [items[j], items[i]];
    }
    return items;
}
