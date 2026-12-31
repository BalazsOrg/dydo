import { readFileSync } from "node:fs";

const plain = (text) => text.replace(/#(\d+);/g, (...match) => String.fromCodePoint(Number(match[1]))).trim();

function frontmatterEnd(lines) {
  if (lines[0]?.trim() !== "---") return 0;
  const close = lines.findIndex((line, i) => i > 0 && line.trim() === "---");
  return close === -1 ? lines.length : close + 1;
}

function readArrow(line, chart, problem) {
  const arrow = /^(\[\*\]|[A-Za-z]\w*)\s*-->\s*([A-Za-z]\w*|\[\*\])\s*(?::\s*(.*))?$/.exec(line);
  if (!arrow) return problem("an arrow the check cannot read: " + line);
  const [, from, to, words] = arrow;
  if (from === "[*]") {
    if (chart.start || words || to === "[*]") problem("a start arrow the check cannot place: " + line);
    else chart.start = to;
    return;
  }
  if (to === "[*]") return problem("an arrow to the end marker, which the model has no step for: " + line);
  const ends = from + " --> " + to;
  if (!words || !plain(words)) problem("an arrow with no words: " + ends);
  else if (ends in chart.arrows) problem("a second arrow between the same two states: " + ends);
  else chart.arrows[ends] = plain(words);
}

function readLine(line, chart, problem) {
  if (line === "stateDiagram-v2") return;
  if (line.includes("-->")) return readArrow(line, chart, problem);
  const state = /^([A-Za-z]\w*)\s*:\s*(.+)$/.exec(line);
  if (!state) problem("a line the check cannot read: " + line);
  else if (state[1] in chart.states) problem("a state declared twice: " + state[1]);
  else chart.states[state[1]] = plain(state[2]);
}

function checkEnds({ states, arrows, start, problems }) {
  for (const ends of Object.keys(arrows))
    for (const end of ends.split(" --> "))
      if (!(end in states)) problems.push("chart.mmd: an arrow from or to a state it does not declare: " + ends);
  if (start && !(start in states)) problems.push("chart.mmd: the start arrow goes to a state it does not declare: " + start);
  if (!start) problems.push("chart.mmd: no start arrow");
}

export function read(path) {
  const chart = { states: {}, arrows: {}, start: undefined, problems: [], visible: [] };
  const lines = readFileSync(path, "utf8").split("\n");
  const body = frontmatterEnd(lines);
  chart.visible.push(...lines.slice(0, body).map((line) => line.trim()).filter((line) => line !== ""));
  for (let i = body; i < lines.length; i++) {
    const line = lines[i].trim();
    if (line === "" || line.startsWith("%%")) continue;
    chart.visible.push(line);
    readLine(line, chart, (what) => chart.problems.push("chart.mmd:" + (i + 1) + ": " + what));
  }
  checkEnds(chart);
  return chart;
}
