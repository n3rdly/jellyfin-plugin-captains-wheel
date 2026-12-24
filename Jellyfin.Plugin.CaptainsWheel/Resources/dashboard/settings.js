// The plugin's settings page in Jellyfin's Dashboard. Only administrators can use it, which the server
// checks for every request.
//
// Jellyfin's web client loads this file as the controller of settings.html. It also provides the
// globals ApiClient and Dashboard.
/* global ApiClient, Dashboard */

/** Gets the names to block from the genres or ratings of an account. */
export function getBlockedNames(entries) {
    return entries.filter(({ isBlocked }) => isBlocked).map(({ name }) => name);
}

/** Gets the label of a genre or rating, for example "Horror (12)". */
export function describeEntry({ name, titleCount, isBlockedForEveryone }, labelWithoutName) {
    return `${name || labelWithoutName} (${isBlockedForEveryone ? 'off for everyone' : titleCount.toLocaleString()})`;
}

function sendRequest(path, options) {
    return ApiClient.ajax({ type: 'GET', url: ApiClient.getUrl('CaptainsWheel/' + path), ...options });
}

function put(path, body, options) {
    return sendRequest(path, { type: 'PUT', data: JSON.stringify(body), contentType: 'application/json', ...options });
}

/** Asks a question. Resolves to whether it was confirmed. */
function confirm(message, title) {
    return new Promise(resolve => {
        Dashboard.confirm(message, title, resolve);
    });
}

class SettingsPage {
    constructor(view) {
        this.form = view.querySelector('#CaptainsWheelForm');
        this.fields = view.querySelector('#CaptainsWheelFields');
        this.tile = view.querySelector('#CaptainsWheelTile');
        this.account = view.querySelector('#CaptainsWheelAccount');
        this.count = view.querySelector('#CaptainsWheelCount');
        this.genres = view.querySelector('#CaptainsWheelGenres');
        this.ratings = view.querySelector('#CaptainsWheelRatings');

        this.isTileEnabled = false; // on the server
        this.shownAccount = ''; // the id, or an empty string for everyone
        this.restrictions = null; // of that account, including changes that are not saved yet
        this.hasUnsavedRestrictions = false;

        // Also when Jellyfin shows the page again after somebody was on another one.
        view.addEventListener('viewshow', () => this.run(() => this.load(), 'The settings could not be loaded.'));
        this.account.addEventListener('change', () => this.changeAccount());
        this.form.addEventListener('submit', event => {
            event.preventDefault();
            this.run(() => this.save(), 'Not everything was saved. Try again.');
        });
    }

    /** Runs an action that sends requests. Nothing can be changed in the meantime. */
    async run(action, errorMessage) {
        const focusedElement = document.activeElement;
        this.fields.disabled = true;
        Dashboard.showLoadingMsg();
        try {
            await action();
        } catch (err) {
            console.error('[CaptainsWheel]', errorMessage, err);
            Dashboard.alert({ title: "Captain's Wheel", message: errorMessage });
        }
        Dashboard.hideLoadingMsg();
        this.fields.disabled = false;
        if (this.form.contains(focusedElement)) {
            focusedElement.focus(); // was lost by disabling it
        }
    }

    async load() {
        this.form.classList.add('hide');
        const { isTileEnabled, accounts } = await sendRequest('Settings', { dataType: 'json' });
        this.isTileEnabled = isTileEnabled;
        this.tile.checked = isTileEnabled;

        this.account.textContent = '';
        this.account.append(new Option('Everyone', ''), ...accounts.map(({ id, name }) => new Option(name, id)));
        await this.loadRestrictions('');
        this.form.classList.remove('hide');
    }

    async changeAccount() {
        const account = this.account.value;
        this.account.value = this.shownAccount; // until the other account's have been loaded
        const canChange = !this.hasUnsavedRestrictions
            || await confirm('The changes you made to these parental controls are not saved.', 'Discard changes?');
        if (canChange) {
            await this.run(() => this.loadRestrictions(account), "This account's parental controls could not be loaded.");
        }
    }

    async loadRestrictions(account) {
        this.showRestrictions(await sendRequest(this.getRestrictionsPath(account), { dataType: 'json' }));
        this.shownAccount = account;
        this.account.value = account;
    }

    async save() {
        // The parental controls first: if one of the two fails, it should not be them.
        const blockedNames = {
            blockedGenres: getBlockedNames(this.restrictions.genres),
            blockedRatings: getBlockedNames(this.restrictions.ratings)
        };
        this.showRestrictions(await put(this.getRestrictionsPath(this.shownAccount), blockedNames, { dataType: 'json' }));

        const enabled = this.tile.checked;
        if (enabled !== this.isTileEnabled) {
            await put('HomeScreenTile', { enabled });
            this.isTileEnabled = enabled;
        }
        Dashboard.processPluginConfigurationUpdateResult();
    }

    getRestrictionsPath(account) {
        return account ? 'Restrictions/' + account : 'Restrictions';
    }

    showRestrictions(restrictions) {
        this.restrictions = restrictions;
        this.hasUnsavedRestrictions = false;
        this.showEntries(this.genres, restrictions.genres, 'No genre listed');
        this.showEntries(this.ratings, restrictions.ratings, 'No rating listed');
        const { wheelCount, titleCount } = restrictions;
        this.count.textContent = `${wheelCount.toLocaleString()} of ${titleCount.toLocaleString()} titles are on the wheel.`;
    }

    showEntries(list, entries, labelWithoutName) {
        list.textContent = '';
        list.append(...entries.map(entry => this.createCheckbox(entry, labelWithoutName)));
    }

    createCheckbox(entry, labelWithoutName) {
        const row = document.createElement('label');
        // Jellyfin's custom elements only work if they are created from HTML.
        row.innerHTML = '<input type="checkbox" is="emby-checkbox"><span></span>';

        // Names come from the library and are untrusted, so they are only ever set as text.
        row.querySelector('span').textContent = describeEntry(entry, labelWithoutName);

        // What is blocked for everyone cannot be changed here. The account's own setting is kept, so
        // that it still applies if everyone's is lifted.
        const input = row.querySelector('input');
        input.checked = !entry.isBlocked && !entry.isBlockedForEveryone;
        input.disabled = entry.isBlockedForEveryone;
        input.addEventListener('change', () => {
            entry.isBlocked = !input.checked;
            this.hasUnsavedRestrictions = true;
            this.count.textContent = 'You have unsaved changes.';
        });
        return row;
    }
}

/** Called by Jellyfin's web client with the element of the page. */
export default function (view) {
    new SettingsPage(view);
}
