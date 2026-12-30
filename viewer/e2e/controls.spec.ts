import { expect, test, type Locator, type Page } from '@playwright/test';
import { loadGraph } from '../fixtures/loadGraph';
import { everyPlate, issueId, mapUrl, node, SCENARIO_PROJECT, serveFixtures } from './serveFixtures';

const graph = loadGraph('graph-scenario.json');
const tooltip = (page: Page) => page.getByRole('tooltip');

async function openScenario(page: Page, expanded: string[] = []) {
  await serveFixtures(page);
  await page.goto(mapUrl(SCENARIO_PROJECT, issueId(graph, 'DYD-268'), expanded));
  await expect(node(page, 'DYD-268')).toBeVisible();
}

const zoomOf = (page: Page) => page.locator('.react-flow__viewport').evaluate((viewport) => new DOMMatrix(getComputedStyle(viewport).transform).a);

/** The empty space over and under the first letters of an element's text, in pixels of the page, read from what is painted. */
async function spaceAround(page: Page, element: Locator): Promise<{ over: number; under: number }> {
  const area = await element.evaluate((box) => {
    const range = document.createRange();
    const text = document.createTreeWalker(box, NodeFilter.SHOW_TEXT).nextNode();
    if (text === null) throw new Error('no text to measure');
    range.setStart(text, 0);
    range.setEnd(text, 3);
    const [letters, around] = [range.getBoundingClientRect(), box.getBoundingClientRect()];
    return { x: letters.x, width: letters.width, y: around.y, height: around.height };
  });
  const picture = (await page.screenshot({ clip: area })).toString('base64');
  return page.evaluate(async ({ source, height }) => {
    const image = new Image();
    image.src = `data:image/png;base64,${source}`;
    await image.decode();
    const canvas = document.createElement('canvas');
    [canvas.width, canvas.height] = [image.width, image.height];
    const context = canvas.getContext('2d');
    if (context === null) throw new Error('no canvas');
    context.drawImage(image, 0, 0);
    const { data } = context.getImageData(0, 0, image.width, image.height);
    const at = (x: number, y: number) => data[(y * image.width + x) * 4] ?? 0;
    // The border is the only other thing in the way: rows are read a tenth of the height inside it.
    const edge = Math.ceil(image.height / 10);
    const paper = at(0, edge);
    const inked = [...Array(image.height - 2 * edge).keys()].map((row) => row + edge).filter((row) => [...Array(image.width).keys()].some((x) => Math.abs(at(x, row) - paper) > 90));
    const scale = image.height / height;
    return { over: (inked[0] ?? 0) / scale, under: (image.height - 1 - (inked.at(-1) ?? 0)) / scale };
  }, { source: picture, height: area.height });
}

test.describe('text in its box', () => {
  test.use({ deviceScaleFactor: 4, colorScheme: 'light' });

  test('trap: DYD-5204, Balázs 30 December 2026, the ticket number sat a pixel too high in its button | stands in the middle of it, at 100 % and zoomed in', async ({ page }) => {
    await openScenario(page);
    const number = node(page, 'DYD-268').locator('.linear-link');
    await expect.poll(() => zoomOf(page)).toBe(1);
    const zooms = [1];
    for (const step of [0, 1, 2]) {
      const { over, under } = await spaceAround(page, number);
      expect(over, `a number was found at step ${String(step)}`).toBeGreaterThan(2);
      expect(Math.abs(over - under) / 2, `step ${String(step)}: ${String(over)} over, ${String(under)} under`).toBeLessThanOrEqual(0.5 * (zooms.at(-1) ?? 1));
      await page.getByRole('button', { name: 'Zoom In' }).click();
      await expect.poll(() => zoomOf(page)).toBeGreaterThan((zooms.at(-1) ?? 1) + 0.01);
      zooms.push(await zoomOf(page));
    }
  });

  test('stands in the middle of the other buttons and chips too', async ({ page }) => {
    await openScenario(page, everyPlate(graph));
    const card = '[data-identifier="DYD-268"]';
    const boxes = { label: `${card} .label-chip`, pickable: `${card} .pickable-badge`, expand: '[data-identifier="DYD-265"] .plate-toggle', project: '.picker-trigger', refresh: '.refresh-button', collapse: '.toolbar > button:has-text("Collapse")' };
    for (const [name, selector] of Object.entries(boxes)) {
      const { over, under } = await spaceAround(page, page.locator(selector).first());
      expect(Math.abs(over - under) / 2, `${name}: ${String(over)} over, ${String(under)} under`).toBeLessThanOrEqual(name === 'expand' ? 1 : 0.6);
    }
  });
});

test('contract: DYD-5204, Balázs 30 December 2026 (one chevron everywhere, and Team and Project look alike) | draws every fold with one chevron, 8 px from its end, which turns as it opens', async ({ page }) => {
  await openScenario(page);
  await page.getByText('Legend', { exact: true }).click();
  await page.getByRole('button', { name: /^Project / }).click();
  await expect(page.locator('.picker-trigger .chevron')).toHaveCSS('rotate', '180deg');
  await expect(page.locator('.legend .chevron')).toHaveCSS('rotate', '180deg');
  await expect(page.locator('.picker-closed .chevron')).toHaveCSS('rotate', 'none');
  const folds = { team: '.select', project: '.picker-trigger', closed: '.picker-closed', legend: '.legend' };
  const looks = await Promise.all(Object.values(folds).map((selector) => page.locator(selector).evaluate((fold) => {
    const chevron = fold.querySelector('.chevron');
    if (chevron === null) throw new Error('no chevron');
    const { right } = chevron.getBoundingClientRect();
    return { drawing: chevron.innerHTML, width: chevron.getBoundingClientRect().width, end: Math.round(fold.getBoundingClientRect().right - right) };
  })));
  expect(new Set(looks.map(({ drawing }) => drawing)).size).toBe(1);
  expect(looks.map(({ width }) => width)).toEqual([12, 12, 12, 12]);
  looks.forEach(({ end }) => expect([8, 9]).toContain(end));

  const outside = (selector: string) => page.locator(selector).evaluate((box) => {
    const { height, borderRadius, borderColor, fontSize, color } = getComputedStyle(box);
    return { height, borderRadius, borderColor, fontSize, color };
  });
  expect(await outside('.toolbar select')).toEqual(await outside('.picker-trigger'));
});

test('trap: DYD-5204, the cards under the open legend showed through its text | covers what it lies on, in both themes', async ({ page }) => {
  await openScenario(page);
  for (const theme of ['Light', 'Dark']) {
    await page.getByRole('button', { name: `${theme} theme` }).click();
    await expect(page.locator('.legend')).toHaveCSS('background-color', /^rgb\(/);
    await expect(page.locator('.legend')).toHaveCSS('opacity', '1');
  }
});

test('contract: DYD-5204, Balázs 30 December 2026 (no browser tooltip is left on the map) | draws no title of the browser\'s, whatever is open', async ({ page }) => {
  await openScenario(page);
  await page.getByText('Legend', { exact: true }).click();
  await page.getByRole('button', { name: /^Project / }).click();
  await expect(page.locator('.picker-popup')).toBeVisible();
  await expect(page.locator('body [title], body title')).toHaveCount(0);
});

test.describe('the tooltip', () => {
  test('contract: DYD-5204 (it stays inside the window) | lies whole in the window at each edge of it', async ({ page }) => {
    await openScenario(page);
    const link = node(page, 'DYD-268').locator('.linear-link');
    const { width, height } = page.viewportSize() ?? { width: 0, height: 0 };
    // Where the middle of the number goes: close to the left edge, to the right one and to the lower one.
    for (const [x, y] of [[12, height / 2], [width - 12, height / 2], [width / 4, height - 8]] as const) {
      const from = await link.boundingBox();
      if (from === null) throw new Error('no number');
      await page.locator('.react-flow__viewport').evaluate((viewport, [dx, dy]) => {
        const { a, d, e, f } = new DOMMatrix(getComputedStyle(viewport).transform);
        viewport.style.transform = `translate(${String(e + dx)}px, ${String(f + dy)}px) scale(${String(Math.min(a, d))})`;
      }, [x - from.x - from.width / 2, y - from.y - from.height / 2] as const);
      await page.mouse.move(x, y);
      await expect(tooltip(page)).toHaveText('Open DYD-268 in Linear');
      const box = await tooltip(page).boundingBox();
      if (box === null) throw new Error('no tooltip');
      expect([box.x >= 8, box.y >= 8, box.x + box.width <= width - 8, box.y + box.height <= height - 8], `at ${String(x)}, ${String(y)}`).toEqual([true, true, true, true]);
      await page.keyboard.press('Escape');
      await expect(tooltip(page)).toHaveCount(0);
      await page.mouse.move(width / 2, height / 3);
    }
  });

  test('contract: DYD-5204 (it does not block clicks) | lets the pointer through to what it covers', async ({ page }) => {
    await openScenario(page);
    await page.getByRole('button', { name: 'Dark theme' }).hover();
    await expect(tooltip(page)).toHaveText('Dark theme');
    const box = await tooltip(page).boundingBox();
    if (box === null) throw new Error('no tooltip');
    const under = await page.evaluate(({ x, y }) => document.elementFromPoint(x, y)?.closest('.tooltip') ?? null, { x: box.x + 4, y: box.y + 4 });
    expect(under).toBeNull();
  });

  test('contract: DYD-5204 (it opens on keyboard focus) | opens on the way through the toolbar with Tab', async ({ page }) => {
    await openScenario(page);
    await page.getByRole('button', { name: 'Light theme' }).focus();
    await page.keyboard.press('Tab');
    await expect(tooltip(page)).toHaveText('Dark theme');
    await expect(page.getByRole('button', { name: 'Dark theme' })).toBeFocused();
  });

  test('trap: DYD-5204, a tooltip left its card behind as the map moved | goes with its card', async ({ page }) => {
    await openScenario(page);
    const link = node(page, 'DYD-268').locator('.linear-link');
    await link.hover();
    await expect(tooltip(page)).toBeVisible();
    await page.locator('.react-flow__viewport').evaluate((viewport) => {
      viewport.style.transform = `${viewport.style.transform} translate(-120px, 60px)`;
    });
    await expect.poll(async () => {
      const [box, at] = [await tooltip(page).boundingBox(), await link.boundingBox()];
      return box === null || at === null ? null : Math.abs(box.x + box.width / 2 - at.x - at.width / 2) < 2 && box.y - at.y - at.height < 8;
    }).toBe(true);
  });
});
