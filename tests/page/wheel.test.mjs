import assert from 'node:assert/strict';
import { beforeEach, test } from 'node:test';

import { Wheel } from '../../Jellyfin.Plugin.CaptainsWheel/Resources/page/wheel.js';

const SPIN_DURATION = 7000;

let currentTime;

/** A canvas that ignores all drawing. Every character is ten pixels wide. */
function createCanvas(width = 800, height = 600, methods = { measureText: text => ({ width: text.length * 10 }) }) {
    const context = new Proxy(methods, { get: (target, name) => target[name] ?? (() => {}) });
    return {
        getContext: () => context,
        parentElement: { getBoundingClientRect: () => ({ width, height }) }
    };
}

function createWheel(titleCount) {
    const wheel = new Wheel(createCanvas());
    wheel.setTitles(Array.from({ length: titleCount }, (_, index) => ({ name: `Movie ${index}` })));
    return wheel;
}

beforeEach(() => {
    currentTime = 0;
    globalThis.devicePixelRatio = 1;
    globalThis.ResizeObserver = class {
        observe() {}
    };
    globalThis.performance = { now: () => currentTime };
    globalThis.requestAnimationFrame = callback => {
        currentTime += 1000 / 60;
        setImmediate(callback, currentTime);
    };
});

// The server confirms the winner before the wheel moves, so stopping anywhere else would show a
// different title from the one that is opened.
test('spinTo stops at the chosen title', async () => {
    for (const titleCount of [1, 2, 3, 59, 60, 61, 133, 134, 1000]) {
        const wheel = createWheel(titleCount);
        for (const index of [0, Math.floor(titleCount / 2), titleCount - 1]) {
            for (const offset of [-0.3, 0, 0.3]) {
                await wheel.spinTo(index, offset, 0, () => {});
                assert.equal(wheel.currentTitle.name, `Movie ${index}`, `${titleCount} titles, offset ${offset}`);
            }
        }
    }
});

test('spinTo takes the given time and ends slowly', async () => {
    const wheel = createWheel(1000);
    const passed = [];

    await wheel.spinTo(500, 0, SPIN_DURATION, movie => passed.push({ name: movie.name, time: currentTime }));

    assert.ok(Math.abs(currentTime - SPIN_DURATION) < 50, `took ${currentTime} ms`);
    const finalNames = new Set(passed.filter(({ time }) => time > SPIN_DURATION - 2000).map(({ name }) => name));
    assert.ok(finalNames.size >= 5 && finalNames.size <= 7, `${finalNames.size} movies in the last two seconds`);
});

test('spinTo rejects movies that are not on the wheel', async () => {
    const wheel = createWheel(3);
    for (const index of [-1, 3, 1.5, undefined]) {
        await assert.rejects(wheel.spinTo(index, 0, 0, () => {}), RangeError);
    }
});

// A slice gets narrower towards the hub. Titles that go on beyond that cover each other.
test('titles end before their slice is too narrow for them', () => {
    for (const [titleCount, width, height] of [[2, 800, 600], [12, 800, 600], [30, 800, 600], [45, 390, 340], [100, 390, 340], [1000, 800, 600]]) {
        const drawn = [];
        let font = 0;
        const canvas = createCanvas(width, height, {
            measureText: text => ({ width: text.length * font * 0.45 }),
            fillText: (text, right) => drawn.push({ left: right - text.length * font * 0.45, right }),
            set font(value) {
                font = Number(/ (?<size>[\d.]+)px /.exec(value).groups.size);
            }
        });
        const radii = [];
        canvas.getContext().arc = (x, y, radius) => radii.push(radius);
        new Wheel(canvas).setTitles(Array.from({ length: titleCount }, () => ({ name: 'A title that is far too long to fit on any wheel' })));

        const { left, right } = drawn[0];
        const sliceAngle = Math.max((2 * Math.PI) / titleCount, 26 / Math.max(...radii));
        assert.ok(font >= 12 && right - left >= Math.min(130, 0.4 * right), `${titleCount} titles: ${font} px, ${right - left} px wide`);
        assert.ok(left * sliceAngle >= font * 0.8, `${titleCount} titles: ${left * sliceAngle} px high at the end, for ${font} px letters`);
    }
});

test('an empty wheel can be drawn', () => {
    assert.equal(createWheel(0).currentTitle, undefined);
});
