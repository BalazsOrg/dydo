// Edge cases on the page fixture_page.py builds: library text that would end or reshape the data's
// script element, an empty library, a cycle whose ends do not link directly, and two root context
// files referencing the same files; in the roots library AGENTS.md references a skill, so its
// arrows are claimed there whatever dydo's AGENTS.md references.
import {layoutClaim} from './claims-layout.mjs';
import {rootLayoutClaim, rootArrowsClaim} from './claims-root.mjs';

export async function fixtureClaims(ctx){
  const {d, claim, assert, load, openTab, setToggle} = ctx;
  await load();
  await claim('data: a library whose text holds "<!--<script" and "</script>" renders its tabs and that text', async () => {
    const s = await d.fn(() => ({tabs: [...document.querySelectorAll('.tab')].filter(__seen).length, libs: LIBS.length,
      boxes: [...document.querySelectorAll('#world .n')].filter(__seen).length,
      text: LIBS.find(l => l.key === 'hostile').nodes.find(n => n.id === 'skills/alpha/SKILL.md').text}));
    assert(s.tabs === 4 && s.libs === 4 && s.boxes === 4, `tabs ${s.tabs}, libraries ${s.libs}, boxes ${s.boxes}`);
    assert(s.text.includes('<!--<script> here, and </script> closes nothing.'), `the text came through as "${s.text}"`);
  });
  await claim('cycles: a cycle is shown as its component, never as a chain of files that do not link', async () => {
    await setToggle('#tStats', true);
    const c = await d.fn(() => ({cycles: [...document.querySelectorAll('#stats li[data-cycle]')].filter(__seen)
      .map(li => [...li.querySelectorAll('a[data-go]')].filter(__seen).map(a => a.dataset.go).sort()),
    text: document.querySelector('#stats [data-stat="cycles"]').textContent}));
    assert(JSON.stringify(c.cycles) === JSON.stringify([['skills/alpha/SKILL.md', 'skills/beta/SKILL.md', 'skills/gamma/SKILL.md']]),
      `cycles shown ${JSON.stringify(c.cycles)}`);
    assert(!c.text.includes('⇄'), `a cycle reads as linked pairs: "${c.text}"`);
  });
  await claim('stats: an empty library renders its panel and canvas without throwing', async () => {
    const before = d.errors.length;
    await openTab('empty');
    const s = await d.fn(() => ({skills: (b => __seen(b) && b.textContent)(document.querySelector('#stats [data-stat="skills"] b')),
      boxes: document.querySelectorAll('#world .n').length}));
    assert(d.errors.length === before, d.errors.slice(before).join(' | '));
    assert(s.skills === '0' && s.boxes === 0, `skills tile ${s.skills}, boxes ${s.boxes}`);
  });
  await setToggle('#tStats', false);
  await layoutClaim(ctx, 'roots', {'skills/alpha/SKILL.md': 'AGENTS.md', 'skills/beta/SKILL.md': 'CLAUDE.md'},
    ', even where the walk from AGENTS.md finds CLAUDE.md -> beta closing a cycle');
  await rootLayoutClaim(ctx, 'roots');
  await rootArrowsClaim(ctx, 'roots', {atLeastOne: true});
  await layoutClaim(ctx, 'tie', {'skills/shared/SKILL.md': 'AGENTS.md', 'skills/one/SKILL.md': 'CLAUDE.md'},
    ', AGENTS.md winning a file both reference though CLAUDE.md references more');
}
