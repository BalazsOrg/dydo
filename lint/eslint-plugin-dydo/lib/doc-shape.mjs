import { violation } from './violation.mjs';

const oneLineTags = new Set(['param', 'returns', 'return', 'throws', 'exception']);

const blockTag = /^@([^\s{]+)/u;

export const check = (lines) => {
  let summaryLines = 0;
  let tag = null;
  for (const line of lines.filter((text) => text.length > 0)) {
    const opened = blockTag.exec(line);
    if (opened && !oneLineTags.has(opened[1])) {
      return violation('tag', { tag: opened[1] });
    }
    if (!opened && tag) {
      return violation('tag-lines', { tag });
    }
    tag = opened ? opened[1] : null;
    summaryLines += opened ? 0 : 1;
  }
  return summaryLines > 2 ? violation('summary-lines') : null;
};
