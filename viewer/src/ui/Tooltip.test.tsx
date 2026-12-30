import { act, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Tooltip } from './Tooltip';

const shown = () => screen.queryByRole('tooltip')?.textContent ?? null;
const wait = (ms: number) => {
  act(() => {
    vi.advanceTimersByTime(ms);
  });
};
const pointAt = (name: string, init = {}) => fireEvent.pointerOver(screen.getByText(name), init);

const page = () => render(<Page refresh />);

function Page({ refresh }: { refresh: boolean }) {
  return (
    <>
      {refresh && (
        <button type="button" data-tip="Refresh the map">
          <span>Refresh</span>
        </button>
      )}
      <span tabIndex={0} aria-label="Three inside" data-tip="Three inside">
        3
      </span>
      <p data-tip-full="A title that goes on" style={{ overflowX: 'hidden' }}>
        A title
      </p>
      <p>plain</p>
      <p data-tip={named(25)}>many</p>
      <p data-tip={named(16)}>enough</p>
      <div tabIndex={0} data-testid="open card">
        <div>
          <p className="title" data-tip-full="An open card with a long name" style={{ overflowX: 'hidden' }}>
            An open card
          </p>
        </div>
      </div>
      <div tabIndex={0} data-testid="card">
        <div>
          <div className="card-name">
            <p className="title" data-tip-full="A card with a long name" style={{ overflowX: 'hidden' }}>
              A card
            </p>
          </div>
        </div>
      </div>
      <Tooltip />
    </>
  );
}

const named = (count: number) => [...Array(count).keys()].map((n) => `T-${String(n + 1)}`).join('\n');

/** jsdom lays nothing out, so the paragraph is told how wide its text is. */
function cut(text: string, width: number) {
  Object.defineProperty(screen.getByText(text), 'scrollWidth', { configurable: true, value: width });
}

/** jsdom matches no :focus-visible of its own. */
function focus(element: Element, byKeyboard = true) {
  vi.spyOn(element, 'matches').mockImplementation((selector) => (selector === ':focus-visible' ? byKeyboard : Element.prototype.matches.call(element.cloneNode(), selector)));
  fireEvent.focusIn(element);
}

describe('Tooltip (DYD-5204)', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('contract: Balázs 30 December 2026 (one tooltip of our own, after a short delay) | opens on what the pointer rests on, and closes as it leaves', () => {
    page();
    pointAt('Refresh');
    wait(200);
    expect(shown()).toBeNull();
    wait(300);
    expect(shown()).toBe('Refresh the map');
    pointAt('plain');
    expect(shown()).toBeNull();
    pointAt('Refresh');
    pointAt('plain');
    wait(1000);
    expect(shown()).toBeNull();
  });

  it('contract: DYD-5204 (it opens on keyboard focus) | opens at once by keyboard, not by a click, and closes with the focus', () => {
    page();
    const button = screen.getByRole('button');
    focus(button, false);
    expect(shown()).toBeNull();
    focus(button);
    expect(shown()).toBe('Refresh the map');
    expect(button.getAttribute('aria-describedby')).toBe(screen.getByRole('tooltip').id);
    fireEvent.focusOut(button);
    expect(shown()).toBeNull();
    expect(button.hasAttribute('aria-describedby')).toBe(false);
  });

  it('trap: DYD-5204, the title of a card without sub-tickets takes no focus of its own | says it in full when the card is reached by keyboard', () => {
    page();
    cut('A card', 400);
    focus(screen.getByTestId('card'));
    expect(shown()).toBe('A card with a long name');
    cut('An open card', 400);
    focus(screen.getByTestId('open card'));
    expect(shown()).toBe('An open card with a long name');
  });

  it.each([
    ['contract: DYD-5204 (it closes on Escape) | closes on Escape and stays closed there', () => fireEvent.keyDown(document.body, { key: 'Escape' })],
    ['contract: DYD-5204 (it does not stand in the way of a click or a drag) | closes as a button goes down', () => fireEvent.pointerDown(screen.getByText('Refresh'))],
    ['contract: DYD-5204 (nor of zooming) | closes as the wheel turns', () => fireEvent.wheel(screen.getByText('Refresh'))],
    ['trap: a tooltip whose element a refresh took away stayed on the map | closes with its element', ({ rerender }: ReturnType<typeof page>) => rerender(<Page refresh={false} />)],
  ])('%s', (_job, end) => {
    const drawn = page();
    pointAt('Refresh');
    wait(500);
    expect(shown()).toBe('Refresh the map');
    end(drawn);
    wait(1000);
    expect(shown()).toBeNull();
  });

  it('opens nothing while the pointer drags, or under a finger', () => {
    page();
    pointAt('Refresh', { buttons: 1 });
    wait(1000);
    pointAt('plain');
    pointAt('Refresh', { pointerType: 'touch' });
    wait(1000);
    expect(shown()).toBeNull();
  });

  it('contract: DYD-5204 (no tooltip repeats what is there to read) | gives a text in full only while part of it is cut off', () => {
    page();
    pointAt('A title');
    wait(500);
    expect(shown()).toBeNull();
    pointAt('plain');
    cut('A title', 400);
    pointAt('A title');
    wait(500);
    expect(shown()).toBe('A title that goes on');
  });

  it('trap: DYD-5354, a long list ended at the edge of the window without a word | names the first and says how many more there are', () => {
    page();
    pointAt('many');
    wait(500);
    expect(shown()).toBe(`${named(15)}\nand 10 more`);
    pointAt('enough');
    wait(500);
    expect(shown()).toBe(named(16));
  });

  it('trap: a screen reader read a name twice where the tooltip says the same | leaves an element named by its tooltip without a second description', () => {
    page();
    focus(screen.getByLabelText('Three inside'));
    expect(shown()).toBe('Three inside');
    expect(screen.getByLabelText('Three inside').hasAttribute('aria-describedby')).toBe(false);
  });
});
