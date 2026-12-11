const analyzerLine = /^\s*(?:\d+(?::\d+)?>)?\s*(<?)(\d+(?:\.\d+)?)\s+<?\d+\s+(\S+) \(([^()]+)\)\s*$/;

const belowResolution = 0.0005;

export const analyzerTimes = (log) => {
  const analyzers = new Map();
  let inAnalyzers = false;
  for (const line of log.split(/\r?\n/)) {
    if (line.includes('Total analyzer execution time')) {
      inAnalyzers = true;
    } else if (line.includes('Total generator execution time')) {
      inAnalyzers = false;
    }
    const match = inAnalyzers ? analyzerLine.exec(line) : null;
    if (match) {
      const [, below, seconds, name, ids] = match;
      const entry = analyzers.get(name) ?? { seconds: 0, ids: ids.split(',').map((id) => id.trim()) };
      entry.seconds += below ? belowResolution : Number(seconds);
      analyzers.set(name, entry);
    }
  }
  return analyzers;
};

export const budgetRun = (projects, { rule, family }) => {
  const total = new Map();
  const enabled = new Set();
  for (const project of projects) {
    for (const [name, entry] of analyzerTimes(project.log)) {
      const sum = total.get(name) ?? { seconds: 0, ids: entry.ids };
      sum.seconds += entry.seconds;
      total.set(name, sum);
    }
    project.enabled.forEach((id) => enabled.add(id));
  }
  const ruleAnalyzers = [...total.values()].filter((entry) => entry.ids.includes(rule));
  if (ruleAnalyzers.length !== 1) {
    throw new Error(`expected one analyzer reporting ${rule}, found ${ruleAnalyzers.length}`);
  }
  const baseline = Object.fromEntries([...total]
    .filter(([name, entry]) => name.startsWith(family) && entry.ids.some((id) => enabled.has(id)))
    .map(([name, entry]) => [name, entry.seconds]));
  if (Object.keys(baseline).length === 0) {
    throw new Error(`no ${family} analyzer has a rule enabled in this build`);
  }
  return { rule: ruleAnalyzers[0].seconds, baseline };
};
