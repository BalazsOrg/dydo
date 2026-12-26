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

const unbraced = (text) => text.replace(/^(\s*)\{(.*)\}(\s*)$/su, '$1 $2 $3');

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
    for (const match of outsideBrackets(unbraced(text)).matchAll(configKey)) {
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

const jsxRuntimes = new Set(['classic', 'automatic']);

const entityName = /^[\p{L}$_][\p{L}\p{N}$_]*(?:\.[\p{L}$_][\p{L}\p{N}$_]*)*$/u;

const jsxPragmasOf = (text) => [...text.matchAll(/@(\S+)(\s+(?:\S.*)?)?$/gmu)]
  .filter((match) => jsxPragmas.has(match[1].toLowerCase()) && (match[2] === undefined || match[2].trim() !== ''))
  .map((match) => {
    const argument = (match[2] ?? '').replace(/\*\/$/u, '');
    const value = /^\s*(\S*)/u.exec(argument)[1];
    return { name: match[1], kind: match[1].toLowerCase(), value, tail: argument.slice(argument.indexOf(value) + value.length) };
  });

const isTypedJsxArgument = ({ kind, value }) => {
  if (kind === 'jsxruntime') {
    return false;
  }
  return kind === 'jsximportsource' ? typedName.test(value) : entityName.test(value);
};

const ignoredBy = ({ kind, value }, { runtime, repeated }) => {
  if (repeated.has(kind) || repeated.has('jsxruntime')) {
    return 'repeated';
  }
  if (kind === 'jsxruntime') {
    return jsxRuntimes.has(value) ? null : 'runtime-value';
  }
  if (kind === 'jsximportsource') {
    if (/^(?:-{2,})?$/u.test(value)) {
      return 'no-argument';
    }
    return runtime === 'classic' ? 'classic-import-source' : null;
  }
  if (!entityName.test(value)) {
    return 'no-argument';
  }
  return runtime === 'classic' ? null : runtime ?? 'runtime-undeclared';
};

export const fileJsx = (comments, firstToken, declared) => {
  const pragmas = comments.filter((comment) => comment.type === 'Block' && comment.range[1] <= firstToken)
    .flatMap((comment) => jsxPragmasOf(fullText(comment)));
  const kinds = pragmas.map((pragma) => pragma.kind);
  const repeated = new Set(kinds.filter((kind, index) => kinds.indexOf(kind) !== index));
  const written = pragmas.find((pragma) => pragma.kind === 'jsxruntime')?.value;
  if (jsxRuntimes.has(written)) {
    return { runtime: written, repeated };
  }
  return { runtime: kinds.includes('jsximportsource') ? 'automatic' : declared, repeated };
};

const typescriptBlockPragma = (text, jsx) => {
  const pragmas = jsxPragmasOf(text);
  if (pragmas.length === 0) {
    return null;
  }
  let content = text.slice(2, -2);
  for (const pragma of pragmas) {
    content = content.replace(new RegExp(`@${pragma.name}\\s*(\\S*)`, 'u'), isTypedJsxArgument(pragma) ? '' : '$1');
  }
  const found = read(content, pragmas.at(-1).tail);
  if (jsx.emitter !== 'typescript') {
    return { ...found, dropped: jsx.emitter ?? 'undeclared' };
  }
  const dropped = pragmas.map((pragma) => ignoredBy(pragma, jsx)).find(Boolean);
  return dropped ? { ...found, dropped } : found;
};

const typescriptPragma = (comment, leading, jsx) => {
  if (!leading) {
    return null;
  }
  const text = fullText(comment);
  return comment.type === 'Line' ? typescriptLinePragma(text) : typescriptBlockPragma(text, jsx);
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
  ['typescript', holds('@', '<'), (comment, leading, jsx) =>
    (comment.value.includes('@ts-') ? typescriptSuppression(comment) : null)
    ?? (mayBePragma.test(comment.value) ? typescriptPragma(comment, leading, jsx) : null)],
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

export const toolDirective = (comment, leading, jsx) => {
  if (comment.type !== 'Shebang' && !mayBeDirective.test(comment.value)) {
    return null;
  }
  for (const [tool, mayHold, readTool] of tools) {
    const found = mayHold(comment.value) ? readTool(comment, leading, jsx) : null;
    if (found !== null) {
      return { content: found.content, reasoned: tool === 'shebang' || isReasoned(comment, found.tail), dropped: found.dropped };
    }
  }
  return null;
};
