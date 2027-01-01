import { filterTitles, parseFilter } from './filter.js';
import { FilterForm } from './filterform.js';
import { getPlayOptions, requestPlayback } from './play.js';
import { randomBelow, shuffle } from './random.js';
import { hasOwnSignIn, sendRequest, signIn, signOut } from './session.js';
import { readStorage, writeStorage } from './storage.js';
import { describeCount, describeFacts, getLinks, getPageLinks } from './text.js';
import { Wheel } from './wheel.js';

const PAGE_TITLE = "Captain's Wheel";
const FILTER_KEY = 'movie_wheel_filter'; // the plugin's old name, so that nobody loses their choice
const SPIN_DURATION = 7000;
const RETRY_DELAY = 10000;
const MAX_PICK_ATTEMPTS = 5;

// Loading the titles can take seconds with a large library, and the wheel doesn't move until it's done. So
// spinning only does that if they are older than this. The server checks the winner every time anyway.
const MAX_TITLES_AGE = 5 * 60 * 1000;

// The result is shown without its poster if that takes longer than this to load.
const MAX_POSTER_DELAY = 1200;

// Starting to play closes the wheel. If that has not happened after this time, home.js is still the one
// from before an update of the plugin.
const MAX_PLAY_DELAY = 1500;

const prefersReducedMotion = matchMedia('(prefers-reduced-motion: reduce)');

// home.js shows this page in a frame on top of Jellyfin's web client.
const jellyfinWindow = window.parent === window ? null : window.parent;

const wheel = new Wheel(byId('wheel'));
const filterForm = new FilterForm(byId('filter'), parseFilter(readStorage(FILTER_KEY)), changeFilter);
let allTitles = []; // everything the account may see, in random order
let titles = []; // the ones on the wheel
let loadedJson = null; // compared with the next response, to keep the wheel as it is if nothing changed
let loadedAt = -Infinity; // when the titles were last known to be current
let isSpinning = false;
let shownTitleId = null;

function byId(id) {
    return document.getElementById(id);
}

class RequestError extends Error {
    constructor(response) {
        super(`Request failed with status ${response.status}`);
        this.status = response.status;
    }
}

// Loading

async function load() {
    try {
        // A canvas does not wait for fonts, so the titles would be drawn in a fallback font.
        await document.fonts.load('700 20px "Big Shoulders"');
    } catch (err) {
        console.warn('[CaptainsWheel] using a fallback font', err);
    }

    try {
        await refreshTitles();
    } catch (err) {
        handleLoadError(err);
        return;
    }

    byId('spin').hidden = false;
    byId('filter').hidden = false;
    byId('signin').hidden = true;
    try {
        await showAccount();
    } catch (err) {
        // The wheel works without it.
        console.warn('[CaptainsWheel] failed to load the account', err);
    }
}

async function showAccount() {
    const response = await sendRequest('Users/Me');
    if (!response.ok) throw new RequestError(response);

    byId('account-name').textContent = `Signed in as ${(await response.json()).Name}`;
    byId('signout').hidden = !(await hasOwnSignIn());
    byId('account').hidden = false;
}

function handleLoadError(err) {
    if (err.status === 401) {
        showSignIn();
        return;
    }

    console.error('[CaptainsWheel] failed to load the titles', err);
    switch (err.status) {
        case 403:
            byId('subtitle').textContent = "This account can't use the wheel right now.";
            return;
        case 500:
            byId('subtitle').textContent = 'The wheel has a problem on the server. Ask whoever runs it to check the Jellyfin log.';
            break;
        default:
            byId('subtitle').textContent = "Can't reach Jellyfin. Trying again…";
    }
    setTimeout(load, RETRY_DELAY);
}

// Makes changed parental controls take effect on pages that were already open.
async function refreshTitles() {
    showTitles(await fetchTitles());
}

async function fetchTitles() {
    const response = await sendRequest('CaptainsWheel/Titles');
    if (!response.ok) throw new RequestError(response);

    return response.text();
}

function showTitles(json) {
    loadedAt = Date.now();
    if (json === loadedJson) return;

    allTitles = shuffle(JSON.parse(json));
    loadedJson = json;
    if (shownTitleId && !allTitles.some(({ id }) => id === shownTitleId)) {
        // The title on the page has just been blocked.
        hideResult();
        byId('poster').removeAttribute('src');
    }
    updateWheel();
}

function updateWheel() {
    const { filter } = filterForm;
    titles = filterTitles(allTitles, filter);
    const isNarrowed = titles.length < filterTitles(allTitles, { ...filter, genres: [], libraries: [] }).length;
    filterForm.showOptions(allTitles);
    byId('title').textContent = PAGE_TITLE;
    byId('subtitle').textContent = describeCount(titles.length, filter, isNarrowed);
    byId('spin').disabled = isSpinning || !titles.length;
    wheel.setTitles(titles);
}

async function refreshIfIdle() {
    if (isSpinning || loadedJson === null) return;
    try {
        const json = await fetchTitles();
        if (!isSpinning) {
            showTitles(json);
        } else if (json !== loadedJson) {
            loadedAt = -Infinity; // the wheel must not change while it turns, so the next spin does this
        }
    } catch (err) {
        // Not shown to the user, because spinning sends a request as well and reports errors.
        console.warn('[CaptainsWheel] failed to refresh the titles', err);
    }
}

function changeFilter(filter) {
    writeStorage(FILTER_KEY, JSON.stringify(filter));
    hideResult();
    updateWheel();
}

// Spinning

async function spin() {
    if (isSpinning || !titles.length) return;

    isSpinning = true;
    byId('spin').disabled = true;
    byId('filter').disabled = true;
    byId('status').textContent = '';
    try {
        const winner = await pickWinner();
        if (winner) {
            hideResult();
            filterForm.collapse();
            const offset = (randomBelow(61) - 30) / 100; // stopping dead center every time looks fake
            const duration = prefersReducedMotion.matches ? 0 : SPIN_DURATION;
            await wheel.spinTo(winner.index, offset, duration, showPassingTitle);
            await showResult(winner.title);
        }
    } catch (err) {
        handleSpinError(err);
    } finally {
        isSpinning = false;
        byId('spin').disabled = !titles.length;
        byId('filter').disabled = false;
    }
}

function handleSpinError(err) {
    if (err.status === 401) {
        showSignIn();
        return;
    }

    console.error('[CaptainsWheel] failed to spin', err);
    byId('status').textContent = "Can't reach the wheel. Check your connection and spin again.";
}

// The winner is picked before the wheel moves. The server confirms that it's still allowed, which may have
// changed since the list was loaded, and that a series has an episode to play. Returns null if nothing is
// left on the wheel.
async function pickWinner() {
    for (let attempt = 0; attempt < MAX_PICK_ATTEMPTS; attempt++) {
        if (Date.now() - loadedAt > MAX_TITLES_AGE) {
            await refreshTitles();
        }
        if (!titles.length) return null;

        const index = randomBelow(titles.length);
        const { id } = titles[index];
        const response = await sendRequest('CaptainsWheel/Titles/' + id);
        if (response.ok) return { index, title: await response.json() };
        if (response.status !== 404) throw new RequestError(response);

        // Other titles may have changed as well.
        loadedAt = -Infinity;
        allTitles = allTitles.filter(title => title.id !== id);
        updateWheel();
    }
    throw new Error('The titles on the wheel keep changing');
}

function showPassingTitle({ name, year }) {
    if (byId('title').textContent !== name) {
        byId('title').textContent = name;
        byId('subtitle').textContent = year || '\u00a0'; // keeps the height of the line
    }
}

async function showResult(title) {
    shownTitleId = title.id;
    byId('result-title').textContent = title.name;
    byId('result-facts').textContent = describeFacts(title);
    byId('result-overview').textContent = title.overview || '';
    await loadPoster(title);

    byId('links').replaceChildren(...createActions(title));
    byId('links').hidden = false;
    byId('ticker').hidden = true;
    byId('result').hidden = false;
    byId('spin').textContent = 'Spin again';
    byId('result-title').focus({ preventScroll: true }); // makes screen readers announce the winner
}

// Without the web client, nothing can be played here.
function createActions(title) {
    if (!jellyfinWindow) return getLinks(title).map(createLink);

    const buttons = getPlayOptions(title).map(createPlayButton);
    buttons.slice(1).forEach(button => button.classList.add('plain'));
    return [...buttons, ...getPageLinks(title).map(createLink)];
}

function createPlayButton(option) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'play';
    button.textContent = option.label;
    button.addEventListener('click', () => {
        requestPlayback(jellyfinWindow, option);
        setTimeout(() => {
            console.warn('[CaptainsWheel] Jellyfin has to be reloaded before the wheel can play something');
            goToItem(option.id);
        }, MAX_PLAY_DELAY);
    });
    return button;
}

function createLink({ id, label }) {
    const link = document.createElement('a');
    link.href = 'web/#/details?id=' + id;
    link.textContent = label;
    link.addEventListener('click', event => {
        if (!jellyfinWindow) return;
        event.preventDefault();
        goToItem(id);
    });
    return link;
}

function hideResult() {
    shownTitleId = null;
    byId('result').hidden = true;
    byId('links').hidden = true;
    byId('ticker').hidden = false;
}

async function loadPoster({ id, posterTag }) {
    const image = byId('poster');
    image.hidden = true;
    image.removeAttribute('src');
    if (!posterTag) return;

    image.onload = () => {
        image.hidden = false;
    };
    image.src = `Items/${id}/Images/Primary?maxWidth=480&quality=85&tag=${encodeURIComponent(posterTag)}`;

    // Waiting keeps the layout from jumping when the poster appears.
    const decoded = image.decode().catch(err => {
        console.warn('[CaptainsWheel] failed to load the poster', err);
    });
    await Promise.race([decoded, new Promise(resolve => setTimeout(resolve, MAX_POSTER_DELAY))]);
}

// Signing in

function showSignIn() {
    allTitles = [];
    loadedJson = null;
    hideResult();
    updateWheel();
    byId('subtitle').textContent = 'Sign in with your Jellyfin account to see your wheel.';
    byId('status').textContent = '';
    byId('spin').hidden = true;
    byId('filter').hidden = true;
    byId('account').hidden = true;
    byId('signin').hidden = false;
    byId('username').focus();
}

async function submitSignIn(event) {
    event.preventDefault();
    const button = byId('signin').querySelector('button');
    button.disabled = true;
    byId('status').textContent = '';
    const errorMessage = await signIn(byId('username').value, byId('password').value);
    byId('password').value = '';
    button.disabled = false;
    if (errorMessage) {
        byId('status').textContent = errorMessage;
    } else {
        await load();
    }
}

// Navigating in Jellyfin's web client, if this page is shown on top of it. home.js closes the wheel
// once the address has changed. Without the web client, the links work as usual.

function goBack(event) {
    if (!jellyfinWindow) return;
    event.preventDefault();
    if (jellyfinWindow.history.length > 1) {
        jellyfinWindow.history.back();
    } else {
        jellyfinWindow.location.hash = '#/home';
    }
}

function goToItem(id) {
    jellyfinWindow.location.hash = '#/details?id=' + id;
}

function onKeyDown(event) {
    if (event.key === 'Escape' && !event.defaultPrevented) {
        goBack(event);
    }
}

byId('spin').addEventListener('click', spin);
byId('wheel').addEventListener('click', spin);
byId('signin').addEventListener('submit', submitSignIn);
byId('signout').addEventListener('click', async () => {
    await signOut();
    showSignIn();
});
byId('back-link').addEventListener('click', goBack);
window.addEventListener('keydown', onKeyDown);
document.addEventListener('visibilitychange', () => {
    if (!document.hidden) {
        refreshIfIdle();
    }
});
load();
