// The browser's storage. Accessing it throws if the browser blocks it. The page works without, but
// forgets the sign-in and the filter when it is closed.

export function readStorage(key) {
    try {
        return localStorage.getItem(key);
    } catch (err) {
        console.warn('[CaptainsWheel] cannot read from the browser storage', err);
        return null;
    }
}

/** Stores a value, or removes it if it is null. */
export function writeStorage(key, value) {
    try {
        if (value === null) {
            localStorage.removeItem(key);
        } else {
            localStorage.setItem(key, value);
        }
    } catch (err) {
        console.warn('[CaptainsWheel] cannot write to the browser storage', err);
    }
}
