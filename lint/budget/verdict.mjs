export const median = (values) => {
  if (values.length === 0) {
    throw new Error('the median of nothing is undefined');
  }
  const sorted = [...values].sort((a, b) => a - b);
  const middle = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
};

export const runRatio = ({ rule, baseline }) => {
  const values = Object.values(baseline);
  if (values.length === 0) {
    throw new Error('the baseline holds no rule');
  }
  const typical = median(values);
  return { rule, typical, ratio: typical > 0 ? rule / typical : Number.POSITIVE_INFINITY };
};

export const verdict = (runs) => {
  const ratios = runs.map(runRatio);
  const ratio = median(ratios.map((run) => run.ratio));
  return { runs: ratios, ratio, withinBudget: ratio <= 1 };
};

const format = (value) => value.toFixed(4);

export const report = (title, unit, result) => [
  title,
  ...result.runs.map((run, index) =>
    `  run ${index + 1}: rule ${format(run.rule)} ${unit}, baseline median ${format(run.typical)} ${unit}, ratio ${run.ratio.toFixed(2)}`),
  `  median ratio ${result.ratio.toFixed(2)}: ${result.withinBudget ? 'within budget' : 'OVER BUDGET'}`,
].join('\n');
