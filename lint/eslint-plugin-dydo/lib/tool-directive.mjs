import { fullText, lines } from './comment-text.mjs';
import { whiteSpace } from './dotnet-text.mjs';

const eslintLabels = new Set([
  'eslint', 'eslint-enable', 'eslint-disable', 'eslint-disable-line', 'eslint-disable-next-line', 'exported', 'global', 'globals',
]);

const blankOut = (match) => ' '.repeat(match.length);

const read = (content, tail = content) => ({ content, tail });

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
  return read(`${eslintArguments(label, directivePart.slice(label.length))}\n${reason}`, separator ? comment.value.slice(separator.index) : '');
};

const lastLineStart = (text) => Math.max(...['\n', '\r', '\u2028', '\u2029'].map((character) => text.lastIndexOf(character))) + 1;

const typescriptSuppression = (comment) => {
  const text = fullText(comment);
  if (comment.type === 'Line') {
    const match = /^\/\/\/?\s*@(?:ts-expect-error|ts-ignore)/u.exec(text);
    return match ? read(text.slice(match[0].length)) : null;
  }
  const start = lastLineStart(text);
  const last = text.slice(start).trimStart();
  const match = /^(?:\/|\*)*\s*@(?:ts-expect-error|ts-ignore)/u.exec(last);
  return match ? read(`${text.slice(2, start)}${last.slice(match[0].length, -2)}`, last.slice(match[0].length, -2)) : null;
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
    const tail = text.slice(tripleSlash[0].length);
    return read([...checked, tail].join('\n'), tail);
  }
  const singleLine = /^\/\/\/?\s*@([^\s:]+)((?:[^\S\r\n]|:).*)?$/mu.exec(text);
  return ['ts-check', 'ts-nocheck'].includes(singleLine?.[1].toLowerCase()) ? read(singleLine[2] ?? '') : null;
};

const jsxPragmas = new Set(['jsx', 'jsxfrag', 'jsximportsource', 'jsxruntime']);

const unlessJsxName = (argument) => (typedName.test(argument) ? '' : argument);

const typescriptBlockPragma = (text) => {
  let content = text.slice(2, -2);
  let tail = null;
  for (const match of text.matchAll(/@(\S+)(\s+(?:\S.*)?)?$/gmu)) {
    const argument = match[2] === undefined || match[2].trim() !== '';
    if (jsxPragmas.has(match[1].toLowerCase()) && argument) {
      tail = (match[2] ?? '').replace(/\*\/$/u, '').replace(/^\s*\S*/u, '');
      content = content.replace(new RegExp(`@${match[1]}\\s*(\\S*)`, 'u'), (_, value) => unlessJsxName(value));
    }
  }
  return tail === null ? null : read(content, tail);
};

const typescriptPragma = (comment, leading, jsxEmitter) => {
  if (!leading) {
    return null;
  }
  const text = fullText(comment);
  if (comment.type === 'Line') {
    return typescriptLinePragma(text);
  }
  const pragma = typescriptBlockPragma(text);
  return pragma && jsxEmitter !== 'typescript' ? { ...pragma, dropped: jsxEmitter ?? 'undeclared' } : pragma;
};

const afterMatch = (pattern) => (comment) => {
  const match = pattern.exec(comment.value);
  return match ? read(comment.value.slice(match[0].length)) : null;
};

const coverageHint = afterMatch(/^\*?\s*(?:istanbul|[cv]8|node:coverage)\s+ignore\s+(?:if|else|next|file|start|stop)(?=\W|$)/u);

const annotation = afterMatch(/^\s*[#@]__(?:PURE|NO_SIDE_EFFECTS|INLINE|NOINLINE|KEY|MANGLE_PROP)__(?=\s|$)/u);

const reSharperSuppression = new RegExp(`^//[${whiteSpace}]*ReSharper[${whiteSpace}]+(?:disable|restore)(?:[${whiteSpace}]|$)`, 'u');

const reSharper = (comment) => {
  const match = comment.type === 'Line' ? reSharperSuppression.exec(fullText(comment)) : null;
  return match ? read(fullText(comment).slice(match[0].length)) : null;
};

const shebang = (comment) => (comment.type === 'Shebang' ? read('') : null);

const always = () => true;

const mayBePragma = /@ts-|@jsx|</i;

const mayBeDirective = /[@<_]|eslint|exported|global|ignore|ReSharper/;

const holds = (...words) => (value) => words.some((word) => value.includes(word));

const tools = [
  ['shebang', always, shebang],
  ['eslint', (value) => /^\s*(?:eslint|exported|global)/.test(value), eslint],
  ['typescript', holds('@', '<'), (comment, leading, jsxEmitter) =>
    (comment.value.includes('@ts-') ? typescriptSuppression(comment) : null)
    ?? (mayBePragma.test(comment.value) ? typescriptPragma(comment, leading, jsxEmitter) : null)],
  ['coverage', holds('ignore'), coverageHint],
  ['annotation', holds('__'), annotation],
  ['resharper', holds('ReSharper'), reSharper],
];

const separator = /\s-{2,}\s/u;

const isReasoned = (comment, tail) => {
  const found = separator.exec(tail);
  return lines(comment).filter((line) => line !== '').length === 1
    && found !== null && /\p{L}/u.test(tail.slice(found.index + found[0].length));
};

export const toolDirective = (comment, leading, jsxEmitter) => {
  if (comment.type !== 'Shebang' && !mayBeDirective.test(comment.value)) {
    return null;
  }
  for (const [tool, mayHold, readTool] of tools) {
    const found = mayHold(comment.value) ? readTool(comment, leading, jsxEmitter) : null;
    if (found !== null) {
      return { content: found.content, reasoned: tool === 'shebang' || isReasoned(comment, found.tail), dropped: found.dropped };
    }
  }
  return null;
};
