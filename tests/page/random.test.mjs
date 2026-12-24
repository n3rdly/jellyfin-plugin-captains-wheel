import assert from 'node:assert/strict';
import { test } from 'node:test';

import { randomBelow, shuffle } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/random.js';

/** Makes the generator return certain values. */
function mockRandomValues(t, ...values) {
    t.mock.method(crypto, 'getRandomValues', array => {
        array[0] = values.shift();
        return array;
    });
}

test('randomBelow returns every value about equally often', () => {
    const counts = new Array(7).fill(0);
    for (let i = 0; i < 70_000; i++) {
        counts[randomBelow(7)]++;
    }

    // Ten standard deviations, so this practically never fails by chance.
    for (const count of counts) {
        assert.ok(Math.abs(count - 10_000) < 930, `uneven distribution: ${counts}`);
    }
});

test('randomBelow discards values that would favor small results', t => {
    // 2^32 = 3 * 1431655765 + 1, so only the highest value is left over.
    mockRandomValues(t, 2 ** 32 - 1, 2 ** 32 - 2);

    assert.equal(randomBelow(3), 2);
});

test('randomBelow rejects maximums it cannot handle', () => {
    for (const max of [0, -1, 1.5, NaN, undefined, 2 ** 32 + 1]) {
        assert.throws(() => randomBelow(max), RangeError);
    }
});

test('shuffle keeps all items and can produce every order', () => {
    const orders = new Set();
    for (let i = 0; i < 1000; i++) {
        const items = shuffle(['a', 'b', 'c']);
        assert.deepEqual([...items].sort(), ['a', 'b', 'c']);
        orders.add(items.join(''));
    }
    assert.equal(orders.size, 6);
    assert.deepEqual(shuffle([]), []);
});
