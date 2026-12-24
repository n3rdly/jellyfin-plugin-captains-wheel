// Runs in Jellyfin's web client. Selecting the wheel's tile or menu entry opens the page of an item
// that only exists for TV apps. This shows the wheel's own page on top of it, for as long as the web
// client stays at that address.
//
// The TV layout is left alone, because the item's page works better with a remote control.

(() => {
    'use strict';

    // Must match IdPrefix in SpinVideoItems.cs
    const ID_PREFIX = '7b0c0c645b0e4a53';

    // The tile links to #/details?id=…, the menus to #/playlists?topParentId=…. Matching any page with
    // the id of a wheel keeps this working if Jellyfin changes that.
    const WHEEL_HASH = new RegExp(`^#/[^?]*\\?(.*&)?(id|topParentId|parentId)=${ID_PREFIX}[0-9a-f]{16}(&|$)`, 'i');

    const PLAY_MESSAGE = 'captains-wheel-play'; // must match play.js

    const root = document.documentElement;
    function isTvLayout() {
        return root.classList.contains('layout-tv');
    }

    let frame = null;
    let originalOverflow = '';

    function update() {
        const shouldBeOpen = WHEEL_HASH.test(window.location.hash) && !isTvLayout();
        if (shouldBeOpen && !frame) {
            open();
        } else if (!shouldBeOpen && frame) {
            close();
        }
    }

    function open() {
        frame = document.createElement('iframe');
        frame.id = 'captains-wheel-frame';
        frame.title = "Captain's Wheel";
        frame.src = '../CaptainsWheel';
        frame.allow = '';
        Object.assign(frame.style, {
            position: 'fixed',
            inset: '0',
            width: '100%',
            height: '100%',
            border: '0',
            zIndex: '2147483647', // the maximum, to be on top of dialogs and players
            background: '#2b0b14'
        });
        frame.addEventListener('load', () => {
            frame?.focus(); // makes the Escape key work
            frame?.contentWindow.addEventListener('pointermove', forwardPointerMove, { passive: true });
        });

        originalOverflow = root.style.overflow;
        root.style.overflow = 'hidden'; // keeps the page behind the wheel from scrolling
        document.body.append(frame);
    }

    function close() {
        frame.remove();
        frame = null;
        root.style.overflow = originalOverflow;
    }

    /**
     * Forwards pointer movement to Jellyfin, which hides the pointer if there is none for a while. It
     * does not receive events from inside the frame.
     */
    function forwardPointerMove({ screenX, screenY, clientX, clientY, pointerType }) {
        document.dispatchEvent(new PointerEvent('pointermove', { screenX, screenY, clientX, clientY, pointerType }));
    }

    /**
     * Opens the page of a movie or episode and plays it. The web client's player is not accessible, but
     * the play buttons on its tiles are: any button with these attributes works in a container for tiles.
     * If playing fails, the page of the item is still there to try again.
     */
    function play({ id, kind, positionTicks }) {
        window.location.hash = '#/details?id=' + id; // closes the wheel as well

        document.body.insertAdjacentHTML('beforeend', `
            <div is="emby-itemscontainer" hidden><button type="button" class="itemAction" data-action="play"></button></div>`);
        const container = document.body.lastElementChild;
        const button = container.firstElementChild;
        Object.assign(button.dataset, {
            id,
            serverid: window.ApiClient.serverId(),
            type: kind,
            mediatype: 'Video',
            positionticks: positionTicks
        });
        // Browsers without support for customized elements only set up the container after this function.
        setTimeout(() => {
            if (!container.classList.contains('itemsContainer')) {
                console.warn('[CaptainsWheel] this version of Jellyfin does not let the wheel play something');
            }
            button.click();
            container.remove();
        });
    }

    /**
     * Opens the wheel for clicks anywhere on its tile except the menu. Jellyfin shows a play button on
     * the tile, which would otherwise play the video for TV apps.
     */
    function onClick(e) {
        const tile = e.target.closest?.(`[data-id^="${ID_PREFIX}"]`);
        if (!tile || isTvLayout() || e.target.closest('[data-action="menu"]')) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        window.location.hash = '#/details?id=' + tile.dataset.id;
    }

    window.addEventListener('click', onClick, true); // capturing, to run before Jellyfin's handlers

    // Only the wheel's own page may start playback.
    window.addEventListener('message', ({ source, origin, data }) => {
        if (frame && source === frame.contentWindow && origin === window.location.origin && data?.type === PLAY_MESSAGE) {
            play(data);
        }
    });

    // Jellyfin's router uses the history API, which does not send events.
    for (const name of ['pushState', 'replaceState']) {
        const original = window.history[name];
        window.history[name] = function (...args) {
            const result = original.apply(this, args);
            queueMicrotask(update);
            return result;
        };
    }
    window.addEventListener('popstate', update);
    window.addEventListener('hashchange', update);
    if (document.body) {
        update();
    } else {
        window.addEventListener('DOMContentLoaded', update);
    }
})();
