import { fullText } from './comment-text.mjs';
import { whiteSpace } from './dotnet-text.mjs';

const eslintLabels = new Set([
  'eslint', 'eslint-enable', 'eslint-disable', 'eslint-disable-line', 'eslint-disable-next-line', 'exported', 'global', 'globals',
]);

const blankOut = (match) => ' '.repeat(match.length);

const typedName = /^(?:[\p{L}$_][\p{L}\p{N}$_]*(?:\.[\p{L}$_][\p{L}\p{N}$_]*)*|(?:@[a-z0-9~-][a-z0-9._~-]*\/)?[a-z0-9~-][a-z0-9._~-]*)$/u;

const ruleId = '(["\']?)@?[\\w$.-]+(?:\\/[\\w$.-]+)*\\1';

const listItem = {
  rule: new RegExp(`^\\s*${ruleId}\\s*$`, 'u'),
  exported: /^\s*(["']?)[\p{L}\p{N}$_]+\1\s*$/u,
};

const globalItem = /^[\p{L}\p{N}$_]+(?::(?:readonly|readable|writable|writeable|off|true|false))?$/u;

const configKey = new RegExp(`(?<=^|[\\s,])${ruleId}(?=\\s*:)`, 'gu');

const outsideBrackets = (text) => {
  let view = '';
  let depth = 0;
  let quote = null;
  let escaped = false;
  for (let index = 0; index < text.length; index++) {
    const character = text[index];
    if (quote) {
      quote = character === quote && !escaped ? null : quote;
      escaped = !escaped && character === '\\';
    } else if (character === '"' || character === "'") {
      quote = character;
    } else {
      depth += '[{('.includes(character) - ']})'.includes(character);
    }
    view += depth > 0 || '[{()}]'.includes(character) ? ' ' : character;
  }
  return view;
};

const eslintArguments = (label, text) => {
  if (label === 'eslint') {
    let masked = text;
    for (const match of outsideBrackets(text).matchAll(configKey)) {
      masked = masked.slice(0, match.index) + blankOut(match[0]) + masked.slice(match.index + match[0].length);
    }
    return masked;
  }
  if (label === 'global' || label === 'globals') {
    const items = text.trim().replace(/(?<!\s)\s*([:,])\s*/gu, '$1').split(/\s|,+/u);
    return items.filter((item) => item && !globalItem.test(item)).join(' ');
  }
  const item = label === 'exported' ? listItem.exported : listItem.rule;
  return text.split(',').filter((name) => !item.test(name)).join(',');
};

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
  const reason = separator ? comment.value.slice(separator.index + separator[0].length).trim() : '';
  return `${eslintArguments(label, directivePart.slice(label.length))}\n${reason}`;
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

const tripleSlashPragmas = new Map([
  ['reference', [['path', 'types', 'lib', 'no-default-lib', 'resolution-mode', 'preserve'],
    ([name, value]) => ['path', 'types', 'lib'].includes(name) || (name === 'no-default-lib' && value === 'true')]],
  ['amd-dependency', [['path', 'name'], ([name]) => name === 'path']],
  ['amd-module', [['name'], ([name]) => name === 'name']],
]);

const tripleSlashAttribute = /\s([\w-]+)\s*=\s*(?:'([^']*)'|"([^"]*)")/gu;

const isMasked = ([name, value]) => name === 'name' || (name !== 'path' && typedName.test(value));

const typescriptLinePragma = (text) => {
  const tripleSlash = /^\/\/\/\s*<(\S+)\s.*?\/>/mu.exec(text);
  if (tripleSlash) {
    const [allowed, recognised] = tripleSlashPragmas.get(tripleSlash[1].toLowerCase()) ?? [[], () => false];
    const attributes = [...tripleSlash[0].matchAll(tripleSlashAttribute)]
      .map(([, name, single, double]) => [name.toLowerCase(), single ?? double]);
    const bare = /^\/\/\/\s*<\S+\s*\/>$/u.test(tripleSlash[0].replace(tripleSlashAttribute, ''));
    if (!bare || !attributes.every(([name]) => allowed.includes(name)) || !attributes.some(recognised)) {
      return null;
    }
    const checked = attributes.filter((attribute) => !isMasked(attribute)).map(([, value]) => value);
    return [...checked, text.slice(tripleSlash[0].length)].join('\n');
  }
  const singleLine = /^\/\/\/?\s*@([^\s:]+)((?:[^\S\r\n]|:).*)?$/mu.exec(text);
  return ['ts-check', 'ts-nocheck'].includes(singleLine?.[1].toLowerCase()) ? singleLine[2] ?? '' : null;
};

const jsxPragmas = new Set(['jsx', 'jsxfrag', 'jsximportsource', 'jsxruntime']);

const unlessJsxName = (argument) => (typedName.test(argument) ? '' : argument);

const typescriptBlockPragma = (text) => {
  let content = text.slice(2, -2);
  let found = false;
  for (const match of text.matchAll(/@(\S+)(\s+(?:\S.*)?)?$/gmu)) {
    const argument = match[2] === undefined || match[2].trim() !== '';
    if (jsxPragmas.has(match[1].toLowerCase()) && argument) {
      found = true;
      content = content.replace(new RegExp(`@${match[1]}\\s*(\\S*)`, 'u'), (_, value) => unlessJsxName(value));
    }
  }
  return found ? content : null;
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
  return match
    ? `${comment.value.slice(0, match.index)}${unlessJsxName(match[1])}${comment.value.slice(match.index + match[0].length)}`
    : null;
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

const webpackOptions = 'webpackChunkName|webpackMode|webpackPrefetch|webpackPreload|webpackIgnore|webpackInclude|webpackExclude'
  + '|webpackExports|webpackFetchPriority';

const webpackPatterns = ['webpackInclude', 'webpackExclude'];

const magicPair = `(?:${webpackOptions})\\s*:\\s*${magicValue}`;

const webpackComment = new RegExp(`^\\s*${magicPair}(?:\\s*,\\s*${magicPair})*\\s*,?\\s*$`, 'u');

const webpackPair = new RegExp(`(${webpackOptions})\\s*:\\s*(${magicValue})`, 'gu');

const webpackMagic = (comment) => {
  if (!webpackComment.test(comment.value)) {
    return null;
  }
  const pairs = [...comment.value.matchAll(webpackPair)].map(([, option, value]) => [webpackPatterns.includes(option), option, value]);
  if (pairs.some(([pattern, , value]) => pattern !== value.startsWith('/'))) {
    return null;
  }
  return pairs.filter(([pattern, option]) => !pattern && option !== 'webpackExports').map(([, , value]) => value).join('\n');
};

const sourceMap = exactly(/^[#@]\s*source(?:Mapping)?URL=\S*\s*$/u);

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

const mayBeDirective = /[@<_]|eslint|exported|global|ignore|node:coverage|webpack|ReSharper|sourceURL|sourceMappingURL/;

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
  ['source-map', holds('sourceURL', 'sourceMappingURL'), sourceMap],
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
    const content = mayHold(comment.value) ? read(comment, leading) : null;
    if (content !== null) {
      return { tool, content };
    }
  }
  return null;
};
