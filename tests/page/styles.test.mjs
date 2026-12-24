import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { test } from 'node:test';

const resources = new URL('../../Jellyfin.Plugin.CaptainsWheel/Resources/', import.meta.url);

// Tools like to remove vendor prefixes, because most projects have a build step that adds them again.
// This plugin has none, so older browsers need them in the source.
test('styles keep the vendor prefixes that older browsers need', async () => {
    const home = await readFile(new URL('client/home.css', resources), 'utf8');
    assert.match(home, /-webkit-mask: (.+);\n\s*mask: \1;/);

    const page = await readFile(new URL('page/style.css', resources), 'utf8');
    const clamped = page.match(/-webkit-box-orient: vertical;\n\s*-webkit-line-clamp: \d+;/g);
    const boxes = page.match(/display: -webkit-box;/g);
    assert.ok(boxes?.length > 0);
    assert.equal(clamped?.length, boxes.length);
});
