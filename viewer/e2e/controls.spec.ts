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

async function expectCentred(page: Page, font: string) {
  const card = '[data-identifier="DYD-268"]';
  const boxes = {
    number: `${card} .linear-link`, label: `${card} .label-chip`, pickable: `${card} .pickable-badge`, expand: '[data-identifier="DYD-265"] .plate-toggle',
    team: '.toolbar .select', project: '.picker-trigger', refresh: '.refresh-button', collapse: '.toolbar > button:has-text("Collapse")', expandAll: '.toolbar > button:has-text("Expand")',
    related: '.toolbar .toggle', legend: '.legend summary',
  };
  for (const [name, selector] of Object.entries(boxes)) {
    const { over, under } = await spaceAround(page, page.locator(selector).first());
    expect(Math.abs(over - under) / 2, `${name}, ${font}: ${String(over)} over, ${String(under)} under`).toBeLessThanOrEqual(0.6);
  }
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
    await expectCentred(page, 'the font here');
  });

  // Any font will do: what sets one apart from the next is how much room it asks for over and under its letters.
  const LOCAL = ['Liberation Sans', 'Arial', 'Noto Sans', 'DejaVu Sans'].map((name) => `local('${name}')`).join(', ');
  for (const [name, ascent, descent] of [['much room over its letters', 130, 10], ['much room under its letters', 70, 60]] as const) {
    test(`trap: DYD-5204, the text of Collapse all was centred in the font of one machine and not of the next | stands in the middle in a font with ${name}`, async ({ page }) => {
      await openScenario(page, everyPlate(graph));
      await page.addStyleTag({ content: `
        @font-face { font-family: Lopsided; src: ${LOCAL}; ascent-override: ${String(ascent)}%; descent-override: ${String(descent)}%; line-gap-override: 0%; }
        :root, .linear-link { font-family: Lopsided !important; }` });
      expect(await page.evaluate(async () => (await document.fonts.load('13px Lopsided')).map(({ status }) => status))).toEqual(['loaded']);
      await expectCentred(page, name);
    });
  }
});

async function spaceAround(page: Page, element: Locator): Promise<{ over: number; under: number }> {
  const area = await element.evaluate((box) => {
    const texts = document.createTreeWalker(box, NodeFilter.SHOW_TEXT);
    let text = texts.nextNode();
    while (text !== null && !/[A-Z0-9]/.test(text.nodeValue ?? '')) text = texts.nextNode();
    if (text === null) throw new Error('no capital to measure');
    const range = document.createRange();
    const at = (text.nodeValue ?? '').search(/[A-Z0-9]/);
    range.setStart(text, at);
    range.setEnd(text, at + 1);
    const [letters, around] = [range.getBoundingClientRect(), box.getBoundingClientRect()];
    // Its left part alone: the tail of the y in "Dydo" reaches under the D.
    return { left: letters.left, right: letters.left + letters.width * 0.6, top: around.top, bottom: around.bottom };
  });
  // A picture has whole pixels, and a box on a zoomed map does not: the picture is taken around it, and the true edges counted from.
  const clip = { x: Math.floor(area.left), y: Math.floor(area.top) - 1, width: Math.ceil(area.right) - Math.floor(area.left), height: Math.ceil(area.bottom) - Math.floor(area.top) + 2 };
  const source = (await page.screenshot({ clip })).toString('base64');
  const ink = await page.evaluate(async ({ data, from, to }) => {
    const image = new Image();
    image.src = `data:image/png;base64,${data}`;
    await image.decode();
    const canvas = document.createElement('canvas');
    [canvas.width, canvas.height] = [image.width, image.height];
    const context = canvas.getContext('2d');
    if (context === null) throw new Error('no canvas');
    context.drawImage(image, 0, 0);
    const pixels = context.getImageData(0, 0, image.width, image.height).data;
    const at = (x: number, y: number) => pixels[(y * image.width + x) * 4] ?? 0;
    const [first, last] = [Math.ceil(from * devicePixelRatio), Math.floor(to * devicePixelRatio)];
    const paper = at(0, first);
    const rows = [...Array(last - first).keys()].map((row) => row + first).filter((row) => [...Array(image.width).keys()].some((x) => Math.abs(at(x, row) - paper) > 90));
    if (rows.length === 0) throw new Error('no ink');
    return { top: (rows[0] ?? 0) / devicePixelRatio, bottom: ((rows.at(-1) ?? 0) + 1) / devicePixelRatio };
    // The border is the only other thing in the way, so the rows are read from a tenth of the height inside the box.
  }, { data: source, from: area.top - clip.y + (area.bottom - area.top) / 10, to: area.bottom - clip.y - (area.bottom - area.top) / 10 });
  return { over: clip.y + ink.top - area.top, under: area.bottom - clip.y - ink.bottom };
}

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
  expect(await outside('.toolbar .select')).toEqual(await outside('.picker-trigger'));
});

test('trap: DYD-5204, the long title of a ticket outside the map ran out of its card and over the arrow | keeps the title of every kind of card inside it', async ({ page }) => {
  await serveFixtures(page);
  const long = <T extends { title: string }>(issue: T): T => ({ ...issue, title: `${issue.title}, and then on and on for far longer than any card on the map is wide`, dueDate: '2026-12-01' });
  await page.route('**/api/graph?*', (route) => route.fulfill({ json: { ...graph, issues: graph.issues.map(long), external: graph.external.map(long) } }));
  await page.goto(mapUrl(SCENARIO_PROJECT, undefined, everyPlate(graph)));
  for (const kind of ['.issue-card:not(.closed)', '.issue-card.closed', '.plate-header', '.external-card']) await expect(page.locator(kind).first()).toBeAttached();
  const spilling = await page.locator('.issue-card, .plate-header, .external-card').evaluateAll((cards) => cards.flatMap((card) => {
    const { right } = card.getBoundingClientRect();
    const out = [...card.querySelectorAll('.title, .due, .assignee, .external-project')].filter((part) => part.getBoundingClientRect().right > right);
    return out.map((part) => `${card.className}: ${part.className}`);
  }));
  expect(spilling).toEqual([]);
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

  test('trap: DYD-5204, a width such as 200.25 was measured as 200, so the tooltip reached into the margin | keeps the whole margin at any width', async ({ page }) => {
    await openScenario(page);
    const { width, height } = page.viewportSize() ?? { width: 0, height: 0 };
    const link = node(page, 'DYD-268').locator('.linear-link');
    const from = await link.boundingBox();
    if (from === null) throw new Error('no number');
    await page.locator('.react-flow__viewport').evaluate((viewport, dx) => {
      viewport.style.transform = `translate(${String(dx)}px, 0) ${viewport.style.transform}`;
    }, width - 12 - from.x - from.width / 2);
    for (const wide of [200.25, 200.5, 200.75]) {
      await page.addStyleTag({ content: `.tooltip { width: ${String(wide)}px; }` });
      await page.mouse.move(width / 2, height - 200);
      await link.hover({ position: { x: 4, y: 9 } });
      await expect(tooltip(page)).toBeVisible();
      const box = await tooltip(page).boundingBox();
      expect(box?.width).toBeCloseTo(wide, 1);
      expect((box?.x ?? width) + (box?.width ?? 0)).toBeLessThanOrEqual(width - 8);
      expect((box?.x ?? 0) + (box?.width ?? 0)).toBeGreaterThan(width - 9.5);
    }
  });

  test('trap: DYD-5354, a list of 25 was cut off after 15 in a low window without a word | ends in how many more there are, whole inside the window', async ({ page }) => {
    await page.setViewportSize({ width: 1000, height: 300 });
    await serveFixtures(page);
    const now = [...Array(25).keys()].map((n) => ({ identifier: `DYD-${String(9000 + n)}`, title: 'A started ticket whose title is long enough to need a second line of the tooltip' }));
    await page.route('**/api/graph?*', (route) => route.fulfill({ json: { ...graph, issues: graph.issues.map((issue) => (issue.identifier === 'DYD-268' ? { ...issue, now } : issue)) } }));
    await page.goto(mapUrl(SCENARIO_PROJECT, issueId(graph, 'DYD-268')));
    await node(page, 'DYD-268').locator('.card-now').hover();
    await expect(tooltip(page)).toContainText(/\nand \d+ more$/, { useInnerText: true });
    const [box, text] = [await tooltip(page).boundingBox(), await tooltip(page).innerText()];
    const lines = text.split('\n');
    expect(lines.length - 1 + Number(/and (\d+) more/.exec(text)?.[1])).toBe(25);
    expect(lines.length).toBeGreaterThan(3);
    expect(await tooltip(page).evaluate((shown) => shown.scrollHeight <= shown.clientHeight)).toBe(true);
    expect((box?.y ?? 0) >= 8 && (box?.y ?? 0) + (box?.height ?? 300) <= 292).toBe(true);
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
