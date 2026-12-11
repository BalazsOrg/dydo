const row = /^(\S+)\s*\|\s*([0-9]+(?:\.[0-9]+)?)\s*\|\s*[0-9.]+%\s*$/;

export const timingTable = (output) => {
  const times = new Map();
  for (const line of output.split(/\r?\n/)) {
    const match = row.exec(line.trim());
    if (match) {
      times.set(match[1], Number(match[2]));
    }
  }
  return times;
};

export const timingRun = (times, { rule, baseline }) => {
  if (!times.has(rule)) {
    throw new Error(`the TIMING table holds no row for ${rule}`);
  }
  const names = baseline ?? [...times.keys()].filter((name) => name !== rule);
  const missing = names.filter((name) => !times.has(name));
  if (missing.length > 0) {
    throw new Error(`the TIMING table holds no row for ${missing.join(', ')}`);
  }
  return { rule: times.get(rule), baseline: Object.fromEntries(names.map((name) => [name, times.get(name)])) };
};
