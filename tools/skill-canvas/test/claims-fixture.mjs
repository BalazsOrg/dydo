// Edge cases on the page fixture_page.py builds: library text that would end or reshape the data's
// script element, an empty library, and a cycle whose ends do not link directly.

export async function fixtureClaims({d, claim, assert, load, openTab, setToggle}){
  await load();
  await claim('data: a library whose text holds "<!--<script" and "</script>" renders its tabs and that text', async () => {
    const s = await d.fn(() => ({tabs: document.querySelectorAll('.tab').length, libs: LIBS.length,
      boxes: document.querySelectorAll('#world .n').length,
      text: LIBS.find(l => l.key === 'hostile').nodes.find(n => n.id === 'skills/alpha/SKILL.md').text}));
    assert(s.tabs === 2 && s.libs === 2 && s.boxes === 4, `tabs ${s.tabs}, libraries ${s.libs}, boxes ${s.boxes}`);
    assert(s.text.includes('<!--<script> here, and </script> closes nothing.'), `the text came through as "${s.text}"`);
  });
  await claim('cycles: a cycle is shown as its component, never as a chain of files that do not link', async () => {
    await setToggle('#tStats', true);
    const c = await d.fn(() => ({cycles: [...document.querySelectorAll('#stats li[data-cycle]')]
      .map(li => [...li.querySelectorAll('a[data-go]')].map(a => a.dataset.go).sort()),
    text: document.querySelector('#stats [data-stat="cycles"]').textContent}));
    assert(JSON.stringify(c.cycles) === JSON.stringify([['skills/alpha/SKILL.md', 'skills/beta/SKILL.md', 'skills/gamma/SKILL.md']]),
      `cycles shown ${JSON.stringify(c.cycles)}`);
    assert(!c.text.includes('⇄'), `a cycle reads as linked pairs: "${c.text}"`);
  });
  await claim('stats: an empty library renders its panel and canvas without throwing', async () => {
    const before = d.errors.length;
    await openTab('empty');
    const s = await d.fn(() => ({skills: document.querySelector('#stats [data-stat="skills"] b')?.textContent,
      boxes: document.querySelectorAll('#world .n').length}));
    assert(d.errors.length === before, d.errors.slice(before).join(' | '));
    assert(s.skills === '0' && s.boxes === 0, `skills tile ${s.skills}, boxes ${s.boxes}`);
  });
  await setToggle('#tStats', false);
}
