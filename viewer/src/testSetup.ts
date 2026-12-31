import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';

declare const jsdom: { window: Window };

if (typeof jsdom !== 'undefined') {
  Object.assign(globalThis, {
    localStorage: jsdom.window.localStorage,
    sessionStorage: jsdom.window.sessionStorage,
  });
}

class ResizeObserverStub {
  observe(): void {}
  unobserve(): void {}
  disconnect(): void {}
}

class DOMMatrixReadOnlyStub {
  readonly m22: number;
  constructor(transform?: string) {
    const scale = /scale\(([\d.]+)\)/.exec(transform ?? '')?.[1];
    this.m22 = scale === undefined ? 1 : Number(scale);
  }
}

const lightOs = () => ({ matches: false, addEventListener: () => undefined, removeEventListener: () => undefined });

Object.assign(globalThis, { ResizeObserver: ResizeObserverStub, DOMMatrixReadOnly: DOMMatrixReadOnlyStub, matchMedia: lightOs });

afterEach(() => {
  cleanup();
});
