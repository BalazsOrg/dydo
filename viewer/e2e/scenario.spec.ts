import { expect, test, type Page } from '@playwright/test';
import { loadGraph } from '../fixtures/loadGraph';
import { DYDO_TEAM, everyPlate, issueId, LARGE_PROJECT, mapUrl, node, SCENARIO_PROJECT, serveFixtures } from './serveFixtures';

const scenario = loadGraph('graph-scenario.json');
const large = loadGraph('graph-large.json');

async function openScenario(page: Page) {
  const served = await serveFixtures(page);
  await page.goto(mapUrl(SCENARIO_PROJECT, undefined, everyPlate(scenario)));
  await expect(node(page, 'DYD-268')).toBeVisible();
  return served;
}

function search(page: Page): URLSearchParams {
  return new URL(page.url()).searchParams;
}

async function expectCentred(page: Page, identifier: string) {
  const pane = await page.locator('.react-flow').boundingBox();
  const box = await node(page, identifier).boundingBox();
  if (pane === null || box === null) throw new Error(`${identifier} or the map is not on screen`);
  expect(Math.abs(box.x + box.width / 2 - (pane.x + pane.width / 2))).toBeLessThan(40);
  expect(Math.abs(box.y + box.height / 2 - (pane.y + pane.height / 2))).toBeLessThan(40);
}

test('selectors write team and Project into the URL and draw the map', async ({ page }) => {
  await serveFixtures(page);
  await page.goto('/');
  await page.getByRole('combobox').first().selectOption({ label: 'Dydo (DYD)' });
  await expect.poll(() => search(page).get('team')).toBe(DYDO_TEAM);
  await page.getByRole('button', { name: 'Project Choose a Project' }).click();
  await page.getByRole('option', { name: 'Visual Linear project map' }).click();
  await expect.poll(() => search(page).get('project')).toBe(SCENARIO_PROJECT);
  await expect(node(page, 'DYD-265')).toBeVisible();
  await page.screenshot({ path: 'e2e/screenshots/scenario.png' });
});

test('trap: DYD-4844, the legend lay on the zoom and fit buttons | each of them can be clicked, also in a small window', async ({ page }) => {
  await serveFixtures(page);
  // It starts folded; left open, it is as large as it was.
  await page.addInitScript(() => localStorage.setItem('dydo-map-legend', 'open'));
  for (const size of [{ width: 1600, height: 1000 }, { width: 900, height: 600 }]) {
    await page.setViewportSize(size);
    await page.goto(mapUrl(SCENARIO_PROJECT));
    await expect(node(page, 'DYD-272').or(page.locator('.react-flow__node')).first()).toBeVisible();
    await expect(page.locator('.legend[open]')).toBeVisible();
    const view = page.locator('.react-flow__viewport');
    for (const name of ['Zoom In', 'Zoom Out', 'Fit View']) {
      const before = await view.getAttribute('style');
      await page.getByRole('button', { name }).click({ timeout: 5000 });
      if (name !== 'Fit View') await expect(view).not.toHaveAttribute('style', before ?? '');
    }
  }
});

test('a Project opens on its top-level tickets, and a reload keeps the plates expanded in the URL', async ({ page }) => {
  await serveFixtures(page);
  await page.goto(mapUrl(SCENARIO_PROJECT));
  await expect(node(page, 'DYD-263')).toBeVisible();
  await expect(node(page, 'DYD-268')).toHaveCount(0);
  await expect(page.locator('.react-flow__node-plate')).toHaveCount(everyPlate(scenario).length);
  await page.getByRole('button', { name: 'Expand DYD-263' }).click();
  await expect(node(page, 'DYD-268')).toBeVisible();
  expect(search(page).getAll('expanded')).toEqual([issueId(scenario, 'DYD-263')]);
  await page.reload();
  await expect(node(page, 'DYD-268')).toBeVisible();
  await expect(node(page, 'DYD-269')).toHaveCount(0);
});

test('a ticket with sub-tickets opens its own map, by mouse and by keyboard, and Back, the path and a reload keep the place (DYD-5204)', async ({ page }) => {
  await serveFixtures(page);
  await page.goto(mapUrl(SCENARIO_PROJECT));
  await node(page, 'DYD-263').locator('.card-bottom').click();
  await expect(node(page, 'DYD-268')).toBeVisible();
  await expect(node(page, 'DYD-263')).toHaveCount(0);
  const [first, second] = [issueId(scenario, 'DYD-263'), issueId(scenario, 'DYD-264')];
  expect(search(page).get('at')).toBe(first);

  // DYD-268 blocks DYD-269, which stands on DYD-264's map: outside here, and a click goes there.
  await expect(node(page, 'DYD-269').locator('.external-project')).toContainText('DYD-264');
  await node(page, 'DYD-269').locator('.title').click();
  await expect(node(page, 'DYD-269').locator('.issue-card')).toBeVisible();
  expect(search(page).get('at')).toBe(second);
  await page.reload();
  await expect(node(page, 'DYD-269').locator('.issue-card')).toBeVisible();

  await page.goBack();
  await expect(node(page, 'DYD-268').locator('.issue-card')).toBeVisible();
  expect(search(page).get('at')).toBe(first);
  await page.getByRole('navigation', { name: 'Path' }).getByRole('button').first().click();
  await expect(node(page, 'DYD-263')).toHaveClass(/selected/);
  expect(search(page).get('at')).toBeNull();

  await node(page, 'DYD-264').locator('button.title').focus();
  await page.keyboard.press('Enter');
  await expect(node(page, 'DYD-269').locator('.issue-card')).toBeVisible();
  expect(search(page).get('at')).toBe(second);
});

test.describe('pickable marker (AC2)', () => {
  test('marks the unassigned, unblocked Todo only', async ({ page }) => {
    await openScenario(page);
    await expect(page.locator('.pickable-badge')).toHaveCount(1);
    await expect(node(page, 'DYD-268').locator('.pickable-badge')).toHaveText('Pickable');
    await expect(node(page, 'DYD-9001').locator('.assignee')).toHaveText('Balazs');
    await expect(node(page, 'DYD-270').locator('.pickable-badge')).toHaveCount(0);
  });

  for (const variant of ['graph-scenario-assigned.json', 'graph-scenario-blocked.json']) {
    test(`loses the marker after a reload serving ${variant}`, async ({ page }) => {
      const served = await openScenario(page);
      served.graphs[SCENARIO_PROJECT] = variant;
      await page.reload();
      await expect(node(page, 'DYD-268')).toBeVisible();
      await expect(page.locator('.pickable-badge')).toHaveCount(0);
    });
  }
});

test.describe('external blockers (AC3)', () => {
  test('an external issue with a Project opens its team and Project, focused', async ({ page }) => {
    await openScenario(page);
    const external = node(page, 'DYD-217');
    await expect(external.locator('.external-card')).toHaveCSS('border-top-style', 'dashed');
    const link = external.getByRole('link', { name: 'Open DYD-217 in Linear' });
    await expect(link).toHaveAttribute('href', large.issues.find((issue) => issue.identifier === 'DYD-217')?.url ?? '');
    await expect(link).toHaveAttribute('target', '_blank');
    await expect(link).toHaveAttribute('rel', 'noopener');
    await external.locator('.title').click();
    await expect.poll(() => search(page).get('project')).toBe(LARGE_PROJECT);
    expect(search(page).get('team')).toBe(DYDO_TEAM);
    expect(search(page).get('focus')).toBe(issueId(large, 'DYD-217'));
    await expect(node(page, 'DYD-217')).toHaveClass(/selected/);
    await expect(node(page, 'DYD-217').locator('.issue-card')).toBeVisible();
    await expectCentred(page, 'DYD-217');
  });

  test('a closed ticket outside is not drawn, only named on the card it blocked', async ({ page }) => {
    await openScenario(page);
    await expect(node(page, 'DYD-198')).toHaveCount(0);
    await expect(page.locator('.work-chip.passed', { hasText: 'DYD-198' }).first()).toBeVisible();
  });
});

test.describe('staying in the map (AC4)', () => {
  test('clicking a card body selects and centres it without leaving the page', async ({ page, context }) => {
    await openScenario(page);
    const origin = new URL(page.url()).origin;
    await node(page, 'DYD-262').locator('.title').click();
    await expect.poll(() => search(page).get('focus')).toBe(issueId(scenario, 'DYD-262'));
    expect(new URL(page.url()).origin).toBe(origin);
    expect(context.pages()).toHaveLength(1);
    await expect(node(page, 'DYD-262')).toHaveClass(/selected/);
    await expect.poll(async () => {
      try {
        await expectCentred(page, 'DYD-262');
        return true;
      } catch {
        return false;
      }
    }).toBe(true);
  });

  test('related links stay hidden until the toggle, then draw dashed without arrowheads', async ({ page }) => {
    await openScenario(page);
    await expect(page.locator('.edge-blocks').first()).toBeAttached();
    await expect(page.locator('.edge-related')).toHaveCount(0);
    await page.getByRole('checkbox', { name: 'Show related' }).check();
    await expect(page.locator('.edge-related').first()).toBeAttached();
    const related = page.locator('.edge-related').first();
    await expect(related).toHaveCSS('stroke-dasharray', '6px, 4px');
    expect(await related.getAttribute('marker-end')).toBeNull();
    const blocking = page.locator('.edge-blocks').first();
    await expect(blocking).toHaveCSS('stroke-dasharray', 'none');
    expect(await blocking.getAttribute('marker-end')).toMatch(/^url\(/);
    await page.screenshot({ path: 'e2e/screenshots/scenario-related.png' });
  });

  test('a closed blocker draws a muted arrow, an open one a strong arrow', async ({ page }) => {
    await openScenario(page);
    const edge = (from: string, to: string) => page.locator(`.react-flow__edge[data-id="blocks:${issueId(scenario, from)}->${issueId(scenario, to)}"] path.react-flow__edge-path`);
    await expect(edge('DYD-261', 'DYD-267')).toHaveCSS('stroke', 'rgb(180, 188, 200)');
    await expect(edge('DYD-269', 'DYD-270')).toHaveCSS('stroke', 'rgb(51, 65, 85)');
    await expect(node(page, 'DYD-261').locator('.issue-card')).toHaveCSS('opacity', '0.55');
  });
});

test('shows the error envelope to the user', async ({ page }) => {
  const served = await serveFixtures(page);
  served.graphs[SCENARIO_PROJECT] = 'error-linear-auth.json';
  await page.goto(mapUrl(SCENARIO_PROJECT));
  await expect(page.getByRole('alert')).toHaveText('linear_auth Linear rejected the API key: Authentication required, not authenticated.');
});
