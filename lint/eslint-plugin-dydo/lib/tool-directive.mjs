import { fullText } from './comment-text.mjs';
import { whiteSpace } from './dotnet-text.mjs';

const eslintLabels = new Set([
  'eslint', 'eslint-enable', 'eslint-disable', 'eslint-disable-line', 'eslint-disable-next-line', 'exported', 'global', 'globals',
]);

const eslint = (comment) => {
  const separator = /\s-{2,}\s/u.exec(comment.value);
  const directivePart = (separator ? comment.value.slice(0, separator.index) : comment.value).trim();
  const label = /^([a-z]+(?:-[a-z]+)*)(?:\s|$)/u.exec(directivePart)?.[1];
  const honoured = eslintLabels.has(label)
    && (comment.type === 'Block' || /^eslint-disable-(?:next-)?line$/u.test(label))
    && (label !== 'eslint-disable-line' || comment.loc.start.line === comment.loc.end.line);
  if (!honoured) {
    return null;
  }
  return separator ? comment.value.slice(separator.index + separator[0].length).trim() : '';
};

const lastLineStart = (text) => Math.max(...['\n', '\r', '\u2028', '\u2029'].map((character) => text.lastIndexOf(character))) + 1;

const typescriptSuppression = (comment) => {
  const text = fullText(comment);
  if (comment.type === 'Line') {
    const match = /^\/\/\/?\s*@(?:ts-expect-error|ts-ignore)/u.exec(text);
    return match ? text.slice(match[0].length) : null;
  }
  const start = lastLineStart(text);
  const last = text.slice(start).trimStart();
  const match = /^(?:\/|\*)*\s*@(?:ts-expect-error|ts-ignore)/u.exec(last);
  return match ? `${text.slice(2, start)}${last.slice(match[0].length, -2)}` : null;
};

const tripleSlashPragmas = {
  reference: [],
  'amd-dependency': ['path'],
  'amd-module': ['name'],
};

const hasArgument = (text, name) => new RegExp(`(\\s${name}\\s*=\\s*)(?:(?:'([^']*)')|(?:"([^"]*)"))`, 'imu').test(text);

const typescriptLinePragma = (text) => {
  const tripleSlash = /^\/\/\/\s*<(\S+)\s.*?\/>/mu.exec(text);
  if (tripleSlash) {
    const required = tripleSlashPragmas[tripleSlash[1].toLowerCase()];
    return required?.every((name) => hasArgument(text, name)) ? text.slice(tripleSlash[0].length) : null;
  }
  const singleLine = /^\/\/\/?\s*@([^\s:]+)((?:[^\S\r\n]|:).*)?$/mu.exec(text);
  return ['ts-check', 'ts-nocheck'].includes(singleLine?.[1].toLowerCase()) ? singleLine[2] ?? '' : null;
};

const jsxPragmas = new Set(['jsx', 'jsxfrag', 'jsximportsource', 'jsxruntime']);

const typescriptBlockPragma = (text) => {
  let reason = text.slice(2, -2);
  let found = false;
  for (const match of text.matchAll(/@(\S+)(\s+(?:\S.*)?)?$/gmu)) {
    const argument = match[2] === undefined || match[2].trim() !== '';
    if (jsxPragmas.has(match[1].toLowerCase()) && argument) {
      found = true;
      reason = reason.replace(new RegExp(`@${match[1]}\\s*\\S*`, 'u'), '');
    }
  }
  return found ? reason : null;
};

const typescriptPragma = (comment, leading) => {
  if (!leading) {
    return null;
  }
  const text = fullText(comment);
  return comment.type === 'Line' ? typescriptLinePragma(text) : typescriptBlockPragma(text);
};

const babelPragmas = ['jsxImportSource', 'jsxRuntime', 'jsx', 'jsxFrag'].map((name) => new RegExp(`^\\s*(?:\\*\\s*)?@${name}\\s+(\\S+)\\s*$`, 'mu'));

const babelPragma = (comment) => {
  const match = babelPragmas.map((pragma) => pragma.exec(comment.value)).find(Boolean);
  return match ? comment.value.slice(0, match.index) + comment.value.slice(match.index + match[0].length) : null;
};

const afterMatch = (pattern) => (comment) => {
  const match = pattern.exec(comment.value);
  return match ? comment.value.slice(match[0].length) : null;
};

const exactly = (pattern, types = ['Line', 'Block']) => (comment) =>
  (types.includes(comment.type) && pattern.test(comment.value) ? '' : null);

const coverageHint = afterMatch(/^\*?\s*(?:istanbul|[cv]8|node:coverage)\s+ignore\s+(?:if|else|next|file|start|stop)(?=\W|$)/u);

const nodeCoverage = exactly(/^ node:coverage (?:ignore next (?:\d+ )?|(?:enable|disable) )$/u, ['Block']);

const annotation = afterMatch(/^\s*[#@]__(?:PURE|NO_SIDE_EFFECTS|INLINE|NOINLINE|KEY|MANGLE_PROP)__(?=\s|$)/u);

const quoted = '(?:"(?:[^"\\\\\\n\\r]|\\\\.)*"|\'(?:[^\'\\\\\\n\\r]|\\\\.)*\')';

const magicValue = `(?:${quoted}|-?\\d+(?:\\.\\d+)?|true|false|null|/(?:[^/\\\\\\n\\r]|\\\\.)+/[a-z]*`
  + `|\\[\\s*(?:${quoted}(?:\\s*,\\s*${quoted})*)?\\s*,?\\s*\\])`;

const magicPair = `webpack[A-Z][A-Za-z]+\\s*:\\s*${magicValue}`;

const webpackMagic = exactly(new RegExp(`^\\s*${magicPair}(?:\\s*,\\s*${magicPair})*\\s*,?\\s*$`, 'u'));

const viteIgnore = exactly(/^\s*@vite-ignore\s*$/u, ['Block']);

const prettierIgnore = (comment) => (comment.value.trim() === 'prettier-ignore' ? '' : null);

const reSharperSuppression = new RegExp(`^//[${whiteSpace}]*ReSharper[${whiteSpace}]+(?:disable|restore)(?:[${whiteSpace}]|$)`, 'u');

const reSharper = (comment) => {
  const match = comment.type === 'Line' ? reSharperSuppression.exec(fullText(comment)) : null;
  return match ? fullText(comment).slice(match[0].length) : null;
};

const shebang = (comment) => (comment.type === 'Shebang' ? '' : null);

const always = () => true;

const mayBePragma = /@ts-|@jsx|</i;

const mayBeDirective = /[@<_]|eslint|exported|global|ignore|node:coverage|webpack|ReSharper/;

const holds = (...words) => (value) => words.some((word) => value.includes(word));

const tools = [
  ['shebang', always, shebang],
  ['eslint', (value) => /^\s*(?:eslint|exported|global)/.test(value), eslint],
  ['typescript', holds('@', '<'), (comment, leading) =>
    (comment.value.includes('@ts-') ? typescriptSuppression(comment) : null)
    ?? (mayBePragma.test(comment.value) ? typescriptPragma(comment, leading) : null)],
  ['babel', holds('@jsx'), babelPragma],
  ['coverage', holds('ignore', 'node:coverage'), (comment) => nodeCoverage(comment) ?? coverageHint(comment)],
  ['annotation', holds('__'), annotation],
  ['webpack', holds('webpack'), webpackMagic],
  ['vite', holds('@vite-ignore'), viteIgnore],
  ['prettier', holds('prettier-ignore'), prettierIgnore],
  ['resharper', holds('ReSharper'), reSharper],
];

// TODO(remove-when: DYD-2458 rules the tool directive's reason, and this seam checks it)
export const toolDirective = (comment, leading) => {
  if (comment.type !== 'Shebang' && !mayBeDirective.test(comment.value)) {
    return null;
  }
  for (const [tool, mayHold, read] of tools) {
    const reason = mayHold(comment.value) ? read(comment, leading) : null;
    if (reason !== null) {
      return { tool, reason };
    }
  }
  return null;
};
