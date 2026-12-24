// Positions are measured in slices. At position 0 the pointer is at the middle of the first title's
// slice. There is a peg halfway between any two slices, so the first one passes at position 0.5.

const FULL_TURN = Math.PI * 2;
const FONT = '"Big Shoulders", "Arial Narrow", sans-serif';

// These match style.css, and WheelDesign.cs for the videos that TV apps play.
const SLICE_COLORS = [
    { fill: '#e3b23c', text: '#2b0b14' }, // mustard
    { fill: '#1f6f78', text: '#f7eedb' }, // teal
    { fill: '#f0e2c4', text: '#2b0b14' }, // ivory
    { fill: '#c8452d', text: '#fff6e6' }, // red
    { fill: '#3d2a52', text: '#f0e2c4' } // purple
];
const RIM = '#7d1f2b';
const PEG = '#f0e2c4';
const POINTER = '#fff6e6';
const POINTER_EDGE = '#2b0b14';

// Sizes in pixels
const RIM_WIDTH = 12;
const HUB_RATIO = 0.14; // of the wheel's radius
const PEG_RADIUS = 2.75;
const MIN_PEG_DISTANCE = 9; // closer pegs would blur into the rim
const TITLE_MARGIN = 20; // between a title and the rim
const HUB_MARGIN = 14; // between a title and the hub
const MIN_FONT_SIZE = 12;
const MAX_FONT_SIZE = 30;
const POINTER_LENGTH = 50;
const POINTER_HALF_HEIGHT = 15;
const POINTER_ROOM = 44; // between the wheel and the right edge of the canvas

// Relative to the font size
const LETTER_WIDTH = 0.45; // on average
const LINE_HEIGHT = 0.85;

// Slices get narrower towards the hub, so titles have to end before that. On a small wheel, smaller
// letters leave room for more of them. The size is chosen so that titles of this length just fit.
const IDEAL_TITLE_LENGTH = 22;

// A passing peg pushes the pointer aside for this part of a slice, by up to about 15 degrees.
const FLICK_LENGTH = 0.3;
const FLICK_ANGLE = 0.9;

// However far the wheel turns, it crosses about this many slices in the last two of seven seconds.
// That keeps the end exciting and the last titles readable. SpinMotion.cs uses the same formula.
const FINAL_SLICES = 5;
const FINAL_TIME_RATIO = 7 / 2;

const MIN_SLICES_PER_SPIN = 60;
const MAX_SLICES_IN_THREE_TURNS = 400; // passing more in seven seconds would only be a blur

/** Unlike %, this never returns a negative number. Slices before the first one have those. */
function wrap(number, length) {
    return ((number % length) + length) % length;
}

export class Wheel {
    #canvas;
    #context;
    #titles = [];
    #position = 0;
    #isSpinning = false;

    // Set by layout()
    #width = 0;
    #height = 0;
    #radius = 0;
    #centerX = 0;
    #centerY = 0;
    #sliceAngle = 0;
    #fontSize = 0;

    /**
     * @param {HTMLCanvasElement} canvas The canvas, which is kept at the size of its parent element.
     */
    constructor(canvas) {
        this.#canvas = canvas;
        this.#context = canvas.getContext('2d');
        new ResizeObserver(() => this.layout()).observe(canvas.parentElement);
    }

    /** The title at the pointer. */
    get currentTitle() {
        return this.#titles[wrap(Math.round(this.#position), this.#titles.length)];
    }

    /** Sets the titles on the wheel, in this order, and turns it back to the first one. */
    setTitles(titles) {
        this.#titles = titles;
        this.#position = 0;
        this.layout();
    }

    /**
     * Turns the wheel to a title.
     * @param {number} index The index of the title.
     * @param {number} offset The distance from the middle of its slice at which to stop, in slices.
     * @param {number} duration The duration in milliseconds, or 0 to skip the animation.
     * @param {(title: object) => void} onMove Called for every frame with the title at the pointer.
     * @returns {Promise<void>} Resolves when the wheel has stopped.
     */
    spinTo(index, offset, duration, onMove) {
        if (!Number.isInteger(index) || index < 0 || index >= this.#titles.length) {
            return Promise.reject(new RangeError(`There is no title ${index} on the wheel`));
        }

        const start = this.#position;
        const stop = this.#getStop(index) + offset;
        const distance = stop - start;
        const easing = Math.max(2, Math.log(distance / FINAL_SLICES) / Math.log(FINAL_TIME_RATIO));
        const startTime = performance.now();
        this.#isSpinning = true;
        return new Promise(resolve => {
            const step = now => {
                const progress = duration ? Math.min(1, Math.max(0, (now - startTime) / duration)) : 1;
                this.#position = stop - distance * (1 - progress) ** easing;
                if (progress === 1) {
                    this.#isSpinning = false;
                    // The same place, but close to 0. Otherwise the position grows with every spin.
                    this.#position = wrap(stop + 0.5, this.#titles.length) - 0.5;
                }
                this.draw();
                onMove(this.currentTitle);
                if (progress < 1) {
                    requestAnimationFrame(step);
                } else {
                    resolve();
                }
            };
            requestAnimationFrame(step);
        });
    }

    /** Gets the next position of a title that is far enough away for a good spin. */
    #getStop(index) {
        const count = this.#titles.length;
        const threeTurns = 3 * count <= MAX_SLICES_IN_THREE_TURNS ? 3 * count : 0;
        const earliest = Math.floor(this.#position) + Math.max(MIN_SLICES_PER_SPIN, threeTurns);
        return earliest + wrap(index - earliest, count);
    }

    /**
     * Fits the wheel to the size of the canvas. With few titles the whole wheel is visible. With many it
     * grows until the titles are readable, and only its edge is in view. Every title always has one
     * slice of the same size, so what is drawn never misrepresents the odds.
     */
    layout() {
        const box = this.#canvas.parentElement.getBoundingClientRect();
        this.#width = box.width;
        this.#height = box.height;

        // Drawing at more than twice the resolution costs time without looking any sharper.
        const scale = Math.min(devicePixelRatio || 1, 2);
        this.#canvas.width = Math.round(box.width * scale);
        this.#canvas.height = Math.round(box.height * scale);
        this.#context.setTransform(scale, 0, 0, scale, 0, 0);

        const count = Math.max(this.#titles.length, 1);
        const readableHeight = Math.max(26, Math.min(box.height / 24, 34)); // of a slice at the rim
        const wholeWheelRadius = Math.max(40, Math.min(box.width - 60, box.height) / 2 - 16);
        const maxRadius = 1.4 * Math.max(box.width, box.height);
        this.#radius = Math.max(wholeWheelRadius, Math.min((count * readableHeight) / FULL_TURN, maxRadius));
        this.#sliceAngle = Math.max(FULL_TURN / count, readableHeight / this.#radius);
        this.#fontSize = this.#getFontSize();
        this.#centerX = box.width - POINTER_ROOM - this.#radius;
        this.#centerY = box.height / 2;
        this.draw();
    }

    #getFontSize() {
        const idealWidth = IDEAL_TITLE_LENGTH * LETTER_WIDTH;
        const largestUpToHub = (this.#radius * (1 - HUB_RATIO) - TITLE_MARGIN - HUB_MARGIN) / idealWidth;
        const largestInSlice = (this.#radius - TITLE_MARGIN) / (idealWidth + LINE_HEIGHT / this.#sliceAngle);
        const largestAtRim = this.#sliceAngle * this.#radius * 0.7;
        return Math.max(MIN_FONT_SIZE, Math.min(largestUpToHub, largestInSlice, largestAtRim, MAX_FONT_SIZE));
    }

    draw() {
        this.#context.clearRect(0, 0, this.#width, this.#height);
        if (!this.#titles.length) return;

        const visible = this.#getVisibleSlices();
        this.#drawSlices(visible);
        this.#drawRim(visible);
        this.#drawPointer();
    }

    #getVisibleSlices() {
        const count = this.#titles.length;
        const isWhole = this.#sliceAngle * count <= FULL_TURN + 1e-6; // tolerates rounding errors
        if (isWhole) return { isWhole, first: 0, last: count - 1, innerRadius: this.#radius * HUB_RATIO };

        const reach = Math.asin(Math.min(1, (this.#height / 2 + 40) / this.#radius)) / this.#sliceAngle + 1;
        return {
            isWhole,
            first: Math.floor(this.#position - reach),
            last: Math.ceil(this.#position + reach),
            innerRadius: Math.max(0, this.#radius - this.#width - 80) // left of the canvas
        };
    }

    #drawSlices({ first, last, innerRadius }) {
        const context = this.#context;
        const half = this.#sliceAngle / 2;
        const narrowestRadius = (this.#fontSize * LINE_HEIGHT) / this.#sliceAngle; // where a line still fits
        const titleEnd = Math.max(innerRadius + HUB_MARGIN, narrowestRadius);
        const maxTitleWidth = Math.min(this.#radius - titleEnd, this.#width - POINTER_ROOM - HUB_MARGIN) - TITLE_MARGIN;
        context.font = `700 ${this.#fontSize}px ${FONT}`;
        context.textAlign = 'right';
        context.textBaseline = 'middle';

        for (let slice = first; slice <= last; slice++) {
            const index = wrap(slice, this.#titles.length);
            const angle = (slice - this.#position) * this.#sliceAngle;
            const color = this.#getColor(index);

            context.beginPath();
            context.arc(this.#centerX, this.#centerY, this.#radius, angle - half, angle + half);
            context.arc(this.#centerX, this.#centerY, innerRadius, angle + half, angle - half, true);
            context.closePath();
            context.fillStyle = color.fill;
            context.fill();

            context.save();
            context.translate(this.#centerX, this.#centerY);
            context.rotate(angle);
            context.fillStyle = color.text;
            context.fillText(this.#shorten(this.#titles[index].name, maxTitleWidth), this.#radius - TITLE_MARGIN, 1);
            context.restore();
        }
    }

    #drawRim({ isWhole, first, last, innerRadius }) {
        const context = this.#context;
        context.lineWidth = RIM_WIDTH;
        context.strokeStyle = RIM;
        context.beginPath();
        context.arc(this.#centerX, this.#centerY, this.#radius, 0, FULL_TURN);
        context.stroke();

        if (this.#sliceAngle * this.#radius > MIN_PEG_DISTANCE) {
            context.fillStyle = PEG;
            for (let slice = first; slice <= last; slice++) {
                const angle = (slice + 0.5 - this.#position) * this.#sliceAngle;
                const x = this.#centerX + Math.cos(angle) * this.#radius;
                const y = this.#centerY + Math.sin(angle) * this.#radius;
                context.beginPath();
                context.arc(x, y, PEG_RADIUS, 0, FULL_TURN);
                context.fill();
            }
        }

        if (isWhole) {
            context.fillStyle = RIM;
            context.beginPath();
            context.arc(this.#centerX, this.#centerY, innerRadius, 0, FULL_TURN);
            context.fill();
        }
    }

    #drawPointer() {
        const context = this.#context;
        const sincePeg = this.#position + 0.5 - Math.floor(this.#position + 0.5);
        const flick = this.#isSpinning && sincePeg < FLICK_LENGTH ? (FLICK_LENGTH - sincePeg) * FLICK_ANGLE : 0;
        context.save();
        context.translate(this.#width - 8, this.#centerY);
        context.rotate(flick);
        context.beginPath();
        context.moveTo(-POINTER_LENGTH, 0);
        context.lineTo(0, -POINTER_HALF_HEIGHT);
        context.lineTo(0, POINTER_HALF_HEIGHT);
        context.closePath();
        context.fillStyle = POINTER;
        context.fill();
        context.lineWidth = 3;
        context.strokeStyle = POINTER_EDGE;
        context.stroke();
        context.restore();
    }

    #getColor(index) {
        const count = this.#titles.length;
        const colorIndex = index % SLICE_COLORS.length;

        // The last slice is next to the first, so they need different colors.
        const clashes = colorIndex === 0 && index === count - 1 && count > 1;
        return SLICE_COLORS[clashes ? 2 : colorIndex];
    }

    /** Shortens a title to the available width. A binary search keeps the number of slow measurements low. */
    #shorten(title, maxWidth) {
        const fits = text => this.#context.measureText(text).width <= maxWidth;
        if (fits(title)) return title;
        let low = 0;
        let high = title.length;
        while (low < high) {
            const middle = Math.ceil((low + high) / 2);
            if (fits(title.slice(0, middle) + '…')) {
                low = middle;
            } else {
                high = middle - 1;
            }
        }
        return title.slice(0, low).trimEnd() + '…';
    }
}
