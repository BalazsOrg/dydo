import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react';

/** What an element says of itself: `data-tip` always, and `data-tip-full` first while part of that text is cut off. */
const HOST = '[data-tip], [data-tip-full]';
const DELAY = 400;
/** The space kept to the element and to the edge of the window. */
const GAP = 6;
const MARGIN = 8;
/** A longer list ends in how many more there are, and so does one with no room for this many. */
const LINES = 16;

interface Tip {
  host: Element;
  text: string;
}

/** The map's only tooltip. It opens on the element pointed at or reached by keyboard, follows it, and takes no pointer events. */
export function Tooltip() {
  const id = useId();
  const [tip, setTip] = useState<Tip | null>(null);
  const box = useRef<HTMLDivElement>(null);

  useEffect(() => watch(setTip), []);

  useLayoutEffect(() => {
    if (tip === null || box.current === null) return undefined;
    const { host, text } = tip;
    const drawn = box.current;
    let frame = 0;
    const follow = () => {
      const now = host.isConnected && isInView(host) ? textOf(host) : null;
      if (now !== text) setTip(now === null ? null : { host, text: now });
      else {
        place(drawn, host);
        frame = requestAnimationFrame(follow);
      }
    };
    frame = requestAnimationFrame(follow);
    fill(drawn, text.split('\n'));
    place(drawn, host);
    if (host.getAttribute('aria-label') !== text) host.setAttribute('aria-describedby', id);
    return () => {
      cancelAnimationFrame(frame);
      host.removeAttribute('aria-describedby');
    };
  }, [tip, id]);

  return tip === null ? null : (
    <div ref={box} id={id} role="tooltip" className="tooltip" />
  );
}

/** Reports the tip to show, or null, as the pointer and the keyboard move. */
function watch(show: (tip: Tip | null) => void): () => void {
  let pointed: Element | null = null;
  let timer: ReturnType<typeof setTimeout> | undefined;
  const open = (host: Element) => {
    const text = textOf(host);
    show(text === null ? null : { host, text });
  };
  const close = () => {
    clearTimeout(timer);
    show(null);
  };
  const onPointer = ({ target, buttons, pointerType }: PointerEvent) => {
    const host = target instanceof Element ? target.closest(HOST) : null;
    if (host === pointed) return;
    const left = pointed !== null;
    pointed = host;
    if (left || host !== null) close();
    if (host !== null && buttons === 0 && pointerType !== 'touch') timer = setTimeout(open, DELAY, host);
  };
  const onLeave = ({ relatedTarget }: PointerEvent) => {
    if (relatedTarget !== null || pointed === null) return;
    pointed = null;
    close();
  };
  const onFocus = ({ target }: FocusEvent) => {
    if (!(target instanceof Element) || !target.matches(':focus-visible')) return;
    // A card reached by keyboard says its title in full.
    const host = target.closest(HOST) ?? target.querySelector(':scope > * > .title[data-tip-full], :scope > * > .card-name > .title');
    if (host === null) return;
    clearTimeout(timer);
    open(host);
  };
  const onKey = ({ key }: KeyboardEvent) => {
    if (key === 'Escape') close();
  };

  // Capture: the map stops some of these from bubbling to the document.
  const listeners = { pointerover: onPointer, pointerout: onLeave, pointerdown: close, wheel: close, focusin: onFocus, focusout: close, keydown: onKey };
  const all = Object.entries(listeners) as [string, EventListener][];
  for (const [type, listener] of all) document.addEventListener(type, listener, { capture: true, passive: true });
  return () => {
    clearTimeout(timer);
    for (const [type, listener] of all) document.removeEventListener(type, listener, { capture: true });
  };
}

function textOf(host: Element): string | null {
  const full = isCut(host) ? host.getAttribute('data-tip-full') : null;
  const text = [full, host.getAttribute('data-tip')].filter((line) => line !== null && line !== '').join('\n');
  return text === '' ? null : text;
}

/** Whether the element or something in it hides part of its text. */
function isCut(host: Element): boolean {
  return [host, ...host.querySelectorAll('*')].some((element) => {
    const { overflowX, overflowY } = getComputedStyle(element);
    // Letters reach a little below their line without being cut.
    return (overflowX !== 'visible' && element.scrollWidth > element.clientWidth + 1) || (overflowY !== 'visible' && element.scrollHeight > element.clientHeight + 4);
  });
}

function isInView(host: Element): boolean {
  const { left, right, top, bottom } = host.getBoundingClientRect();
  return right >= 0 && bottom >= 0 && left <= window.innerWidth && top <= window.innerHeight;
}

/** Under the element, or above it where there is more room, and always whole inside the window. */
function place(box: HTMLElement, host: Element) {
  const at = host.getBoundingClientRect();
  const { width, height } = box.getBoundingClientRect();
  const under = at.bottom + GAP;
  const fits = under + height + MARGIN <= window.innerHeight || at.top < window.innerHeight - at.bottom;
  const x = clamp(at.left + at.width / 2 - width / 2, window.innerWidth - width);
  const y = clamp(fits ? under : at.top - GAP - height, window.innerHeight - height);
  box.style.transform = `translate(${String(x)}px, ${String(y)}px)`;
}

/** A whole pixel, so that the text is sharp, and never past the last one there is room for. */
function clamp(wanted: number, last: number): number {
  return Math.max(MARGIN, Math.min(Math.round(wanted), Math.floor(last - MARGIN)));
}

/** Writes as many of the lines as have room in the window. */
function fill(box: HTMLElement, lines: string[]) {
  const first = lines.length <= LINES ? lines.length : LINES - 1;
  for (let shown = first; shown > 0; shown--) {
    const more = lines.length - shown;
    box.textContent = [...lines.slice(0, shown), ...(more === 0 ? [] : [`and ${String(more)} more`])].join('\n');
    if (box.getBoundingClientRect().height <= window.innerHeight - 2 * MARGIN) return;
  }
}
