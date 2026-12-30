import { expect, test, type Locator, type Page } from '@playwright/test';
import { loadGraph } from '../fixtures/loadGraph';
import { everyPlate, issueId, mapUrl, node, SCENARIO_PROJECT, serveFixtures } from './serveFixtures';

const graph = loadGraph('graph-scenario.json');

async function openScenario(page: Page, expanded: string[] = []) {
  await serveFixtures(page);
  const now = [{ identifier: 'DYD-9000', title: 'Build it' }];
  await page.route('**/api/graph?*', (route) => route.fulfill({ json: { ...graph, issues: graph.issues.map((issue) => (issue.identifier === 'DYD-268' ? { ...issue, now } : issue)) } }));
  await page.goto(mapUrl(SCENARIO_PROJECT, issueId(graph, 'DYD-268'), expanded));
  await expect(node(page, 'DYD-268')).toBeVisible();
}

const zoomOf = (page: Page) => page.locator('.react-flow__viewport').evaluate((viewport) => new DOMMatrix(getComputedStyle(viewport).transform).a);

async function expectCentred(page: Page, font: string) {
  const card = '[data-identifier="DYD-268"]';
  const boxes = {
    number: `${card} .linear-link`, label: `${card} .label-chip`, pickable: `${card} .pickable-badge`, expand: '[data-identifier="DYD-265"] .plate-toggle',
    team: '.toolbar .select', project: '.picker-trigger', refresh: '.refresh-button', collapse: '.toolbar > button:has-text("Collapse")', expandAll: '.toolbar > button:has-text("Expand")',
    related: '.toolbar .toggle', legend: '.legend summary', now: `${card} .card-now`, place: '.external-foot',
  };
  for (const [name, selector] of Object.entries(boxes)) await expectMiddle(page, `${name}, ${font}`, page.locator(selector).first());
  await page.locator('.legend summary').click();
  // The rows of the legend have no capitals of their own.
  await page.locator('.legend-row .line').evaluateAll((lines) => { for (const line of lines) line.textContent = 'H'; });
  for (const row of [0, 3, 4, 5, 7]) await expectMiddle(page, `legend row ${String(row)}, ${font}`, page.locator('.legend-row:has(.line)').nth(row));
  await expectWhole(page.locator('.legend-row'));
  await page.getByRole('button', { name: 'Dark theme' }).hover();
  await expectMiddle(page, `tooltip, ${font}`, page.getByRole('tooltip'));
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

  for (const [name, metrics] of [['the font here', null], ['a font with much room over its letters', { ascent: 130, descent: 10 }], ['a font with much room under its letters', { ascent: 70, descent: 60 }]] as const) {
    test(`trap: DYD-5204, a text was centred in the font of one machine and not of the next | stands in the middle of every button and chip in ${name}`, async ({ page }) => {
      await openScenario(page, everyPlate(graph));
      if (metrics !== null) await setFont(page, metrics);
      await expectCentred(page, name);
    });

    test(`trap: DYD-5204, the badge of a refresh hung 3 px over the middle of its bar | stands in the middle of every notice in ${name}, and the badge in its bar`, async ({ page }) => {
      const served = await serveFixtures(page);
      await page.route('**/api/saved?*', (route) => route.fulfill({ json: { snapshot: { graph, fetchedAt: '2026-10-04T12:00:00Z' } } }));
      let answer!: () => void;
      const held = new Promise<void>((done) => { answer = done; });
      await page.route('**/api/graph?*', async (route) => { await held; await route.fallback(); });
      await page.goto(mapUrl(SCENARIO_PROJECT));
      await expect(page.locator('.saved-map')).toBeVisible();
      if (metrics !== null) await setFont(page, metrics);
      await page.addStyleTag({ content: '.refresh-notice { animation: none !important; }' });
      await expectMiddle(page, 'the saved line', page.locator('.saved-map'));
      await expectWhole(page.locator('.saved-map'));
      answer();
      for (const [graphFile, text] of [[null, 'No changes'], ['graph-scenario-refreshed.json', /^\d+ changed · \d+ new/]] as const) {
        if (graphFile !== null) {
          served.graphs[SCENARIO_PROJECT] = graphFile;
          await page.getByRole('button', { name: 'Refresh' }).click();
        }
        const badge = page.getByRole('status');
        await expect(badge).toHaveText(text);
        await expectMiddle(page, `the badge "${String(text)}"`, badge);
        const [bar, box] = [await page.locator('.map-path').evaluate((path) => path.getBoundingClientRect().top + path.clientHeight / 2), await badge.boundingBox()];
        expect(Math.abs((box?.y ?? 0) + (box?.height ?? 0) / 2 - bar), 'the badge in its bar').toBeLessThanOrEqual(0.5);
        const [beside, own] = [await spaceAround(page, page.locator('.map-path nav strong')), await spaceAround(page, badge)];
        expect(Math.abs(beside.middle - own.middle), 'its text beside the text of the bar').toBeLessThanOrEqual(0.6);
        await expect(page.getByRole('button', { name: 'Refresh' })).toBeEnabled();
      }
      served.graphs[SCENARIO_PROJECT] = 'error-linear-auth.json';
      await page.getByRole('button', { name: 'Refresh' }).click();
      const error = page.getByRole('alert');
      await error.evaluate((strip) => strip.querySelector('strong')?.remove());
      await expectMiddle(page, 'the error', error);
      await expectWhole(error);
    });
  }
});

async function expectMiddle(page: Page, name: string, box: Locator) {
  await expect(box, name).toBeInViewport({ ratio: 0.99, timeout: 5_000 });
  const { over, under } = await spaceAround(page, box);
  expect(Math.abs(over - under) / 2, `${name}: ${String(over)} over, ${String(under)} under`).toBeLessThanOrEqual(0.6);
}

/** The empty space over and under the first capital or digit of an element's text, and its middle, in pixels of the page, read from what is painted. */
async function spaceAround(page: Page, element: Locator): Promise<{ over: number; under: number; middle: number }> {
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
    // The green of each pixel: red text on pink differs in it, and in its red hardly at all.
    const at = (x: number, y: number) => pixels[(y * image.width + x) * 4 + 1] ?? 0;
    const [first, last] = [Math.ceil(from * devicePixelRatio), Math.floor(to * devicePixelRatio)];
    const paper = at(0, first);
    const rows = [...Array(last - first).keys()].map((row) => row + first).filter((row) => [...Array(image.width).keys()].some((x) => Math.abs(at(x, row) - paper) > 90));
    if (rows.length === 0) throw new Error(`no ink in ${JSON.stringify({ first, last, width: image.width, paper })}`);
    return { top: (rows[0] ?? 0) / devicePixelRatio, bottom: ((rows.at(-1) ?? 0) + 1) / devicePixelRatio };
    // The border is the only other thing in the way, so the rows are read from a tenth of the height inside the box.
  }, { data: source, from: area.top - clip.y + (area.bottom - area.top) / 10, to: area.bottom - clip.y - (area.bottom - area.top) / 10 });
  return { over: clip.y + ink.top - area.top, under: area.bottom - clip.y - ink.bottom, middle: clip.y + (ink.top + ink.bottom) / 2 };
}

/** Letters are drawn on whole pixels: a box that ends between two has no middle for them, and pushes what is under it off them too. */
async function expectWhole(boxes: Locator) {
  const heights = await boxes.evaluateAll((all) => all.map((box) => box.getBoundingClientRect().height));
  expect(heights.length).toBeGreaterThan(0);
  expect(heights).toEqual(heights.map(Math.round));
}

async function setFont(page: Page, { ascent, descent }: { ascent: number; descent: number }) {
  // Any font will do: what sets one apart from the next is how much room it asks for over and under its letters.
  const local = ['Liberation Sans', 'Arial', 'Noto Sans', 'DejaVu Sans'].map((name) => `local('${name}')`).join(', ');
  await page.addStyleTag({ content: `
    @font-face { font-family: Lopsided; src: ${local}; ascent-override: ${String(ascent)}%; descent-override: ${String(descent)}%; line-gap-override: 0%; }
    :root, .linear-link { font-family: Lopsided !important; }` });
  expect(await page.evaluate(async () => (await document.fonts.load('13px Lopsided')).map(({ status }) => status))).toEqual(['loaded']);
}

