import { cycleGenre, getOptions, GROUPS, NO_CHOICES, selectOption } from './filter.js';
import { describeSelection } from './text.js';

export class FilterForm {
    #element;
    #filter;

    constructor(element, filter, onChange) {
        this.#element = element;
        this.#filter = filter;
        this.#find('#kinds').querySelector(`input[value="${filter.kind}"]`).checked = true;
        this.#find('#unwatched').checked = filter.isUnwatchedOnly;
        this.#listen(changes => {
            this.#filter = { ...this.#filter, ...changes };
            onChange(this.#filter);
        });
    }

    get filter() {
        return this.#filter;
    }

    showOptions(titles) {
        const genres = getOptions(titles, this.#filter, 'genres');
        const libraries = getOptions(titles, this.#filter, 'libraries');
        this.#showGroup('genres', genres);
        this.#showGroup('libraries', libraries);

        const getNames = (options, state) => options.filter(option => option[state]).map(({ name }) => name);
        const choices = {
            genres: getNames(genres, 'isSelected'),
            excludedGenres: getNames(genres, 'isExcluded'),
            libraries: getNames(libraries, 'isSelected')
        };
        this.#find('summary').textContent = describeSelection(choices, libraries.length > 1);
        this.#find('#clear').hidden = Object.values(choices).every(names => !names.length);
        this.#find('details').hidden = GROUPS.every(group => this.#find('#' + group).hidden);
    }

    // Makes room for the result.
    collapse() {
        this.#find('details').open = false;
    }

    #listen(change) {
        this.#find('#kinds').addEventListener('change', ({ target }) => change({ kind: target.value }));
        this.#find('#unwatched').addEventListener('change', ({ target }) => change({ isUnwatchedOnly: target.checked }));
        // A checkbox has only two states. The filter knows the third, and showOptions corrects the checkbox.
        this.#find('#genres').addEventListener('change', ({ target }) => change(cycleGenre(this.#filter, target.value)));
        this.#find('#libraries').addEventListener('change', ({ target }) => {
            change(selectOption(this.#filter, 'libraries', target.value, target.checked));
        });
        this.#find('#clear').addEventListener('click', () => {
            this.#find('summary').focus(); // the button is about to disappear
            change(NO_CHOICES);
        });
    }

    #showGroup(group, options) {
        const element = this.#find('#' + group);
        element.hidden = options.length < 2 && !options.some(({ isSelected, isExcluded }) => isSelected || isExcluded); // nothing to choose

        // Replacing the options takes the keyboard focus away, so this only does it if they are different.
        const list = element.querySelector('.options');
        const inputs = [...list.querySelectorAll('input')];
        if (inputs.length !== options.length || options.some(({ name }, index) => name !== inputs[index].value)) {
            list.replaceChildren(...options.map(({ name }) => createOption(name)));
        }

        options.forEach(({ name, count, isSelected, isExcluded }, index) => {
            const option = list.children[index];
            const input = option.querySelector('input');
            input.checked = isSelected;
            option.classList.toggle('excluded', isExcluded);
            if (isExcluded) {
                input.setAttribute('aria-label', `${name}, left out`); // otherwise it would only be "not checked"
            } else {
                input.removeAttribute('aria-label');
            }
            option.querySelector('.count').textContent = count.toLocaleString();
        });
    }

    #find(selector) {
        return this.#element.querySelector(selector);
    }
}

function createOption(name) {
    const input = document.createElement('input');
    input.type = 'checkbox';
    input.value = name;

    const count = document.createElement('span');
    count.className = 'count';

    const text = document.createElement('span');
    text.append(name + ' ', count);

    const label = document.createElement('label');
    label.append(input, text);
    return label;
}
