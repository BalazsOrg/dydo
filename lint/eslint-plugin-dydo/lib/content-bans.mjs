import { boundary as b, isWhiteSpace, whiteSpace, wordCharacter } from './dotnet-text.mjs';
import { violation } from './violation.mjs';

const s = `[${whiteSpace}]`;

const w = `[${wordCharacter}.-]`;

const url = new RegExp(`(?:${b}[a-zA-Z][a-zA-Z0-9+.-]*://|${b}[mM][aA][iI][lL][tT][oO]:)(?:(?<=//)(?:[^${whiteSpace}<>"'\\[\\]{}/?#@]*@)?\\[[0-9a-fA-F:.]+(?:%[a-zA-Z0-9._~-]+)?\\])?[^${whiteSpace}<>"'\\[\\]{}]*`, 'gu');

const upstreamReference = new RegExp(`(?<![\\p{L}\\p{N}_.~/\\\\-])[a-zA-Z0-9][a-zA-Z0-9-]*/[a-zA-Z0-9._-]+[#!][0-9]+${b}`, 'gu');

const slashWord = /(?<![\p{L}\p{N}_.~/\\-])(?:[aA][nN][dD]\/[oO][rR]|[iI]\/[oO])(?![\p{L}\p{N}_~/\\-]|\.[\p{L}\p{N}_.~/\\-])/gu;

const fileLine = new RegExp(`${b}${w}*[a-zA-Z]${w}*:[0-9]+${b}`, 'u');

const docTags = 'summary|remarks|returns|param|typeparam|value|example|exception|see|seealso|c|code|para|list|item|term|description'
  + '|paramref|typeparamref|inheritdoc|include';

const extensions = 'cs|csproj|sln|slnx|fs|fsx|vb|razor|cshtml|ts|tsx|js|jsx|mjs|cjs|py|sh|ps1|sql|md|mdx|rst|adoc|txt|json|ya?ml|xml'
  + '|html|css|scss|toml|props|targets';

const extensionlessFileNames = 'Dockerfile|Containerfile|Makefile|GNUmakefile|Jenkinsfile|Vagrantfile|Gemfile|Rakefile|Procfile|Brewfile'
  + '|Justfile';

const fileName = `${b}${w}+\\.(?:${extensions})${b}|${b}(?:${extensionlessFileNames})${b}`;

const path = new RegExp([
  `~/[^${whiteSpace}]`,
  '[\\p{L}_.-]/[\\p{L}\\p{N}_.-]',
  '\\p{N}/[\\p{L}_.-]',
  `(?<=^|[${whiteSpace}\\p{Ps}\\p{Pe}\\p{Pi}\\p{Pf}\`'"<>])/(?!(?:${docTags})>)[\\p{L}\\p{N}_.-]`,
  '(?<![\\p{L}\\p{N}_.])\\.{1,2}[\\\\/]',
  '[\\p{L}\\p{N}_.~-]\\\\[\\p{L}\\p{N}_.$%]',
  '[\\p{L}_)]%[\\\\/]',
  `\\$[({][^(){}${whiteSpace}]+[)}]\\\\`,
  `(?:[\\p{L}\\p{N}_-][\\p{L}_]|\\p{L}\\p{N})(?:/(?=[${whiteSpace}\\p{P}]|$)|\\\\(?=[${whiteSpace}*,;:]|$))`,
  '\\\\\\\\[\\p{L}\\p{N}_.$-]',
  `${b}[a-zA-Z]:[\\\\/]`,
  fileName,
].join('|'), 'u');

const bareFileName = new RegExp(`(?<![/\\\\])(?:${fileName})(?![/\\\\])`, 'gu');

const hash = new RegExp(`${b}(?=[a-fA-F0-9]*[0-9])(?=[a-fA-F0-9]*[a-fA-F])[a-fA-F0-9]{7,40}${b}`, 'u');

const caseless = (word) => word.replace(/[a-z]/gu, (letter) => `[${letter}${letter.toUpperCase()}]`);

const timeWord = new RegExp(
  `${b}(?:${['new', 'old', 'now', 'currently'].map(caseless).join('|')})${b}`
    + `|${b}${['in', 'a', 'real', 'implementation'].map(caseless).join(`${s}+`)}${b}`,
  'u');

const bans = [
  [/:[0-9]/, fileLine, 'file-line', 'a file:line reference'],
  [/[/\\]|\.[a-z]|file/, path, 'path', 'a path'],
  [/[0-9a-fA-F]{7}/, hash, 'hash', 'a commit hash'],
  [/new|old|now|currently|implementation/i, timeWord, 'time-word', 'a time word'],
];

const mayHoldUrl = /:\/\/|mailto:/i;

const mayHoldUpstreamReference = /\/.*[#!][0-9]/s;

const mayHoldSlashWord = /[dDiI]\/[oO]/;

const whiteSpaceRun = new RegExp(`${s}+`, 'gu');

const surrogatePair = /[\uD800-\uDBFF][\uDC00-\uDFFF]/g;

const pathAfterComma = /^,(?:\.{1,2}|~)?[/\\]/;

const urlLength = ([found]) => {
  let depth = 0;
  let open = 0;
  for (let index = 0; index < found.length; index++) {
    if (found[index] === '(' && depth++ === 0) {
      open = index;
    } else if ((found[index] === ')' || (found[index] === ',' && pathAfterComma.test(found.slice(index, index + 4)))) && depth === 0) {
      return index;
    } else if (found[index] === ')') {
      depth--;
    }
  }
  return depth > 0 ? open : found.length;
};

const blankUrls = (text) => {
  const view = asCodeUnits(text);
  let blanked = text;
  url.lastIndex = 0;
  for (let match = url.exec(view); match; match = url.exec(view)) {
    const length = urlLength(match);
    blanked = blanked.slice(0, match.index) + ' '.repeat(length) + blanked.slice(match.index + length);
    url.lastIndex = match.index + length;
  }
  return blanked;
};

const blank = (regex, text, view) => {
  let blanked = text;
  for (const match of view.matchAll(regex)) {
    const spaces = ' '.repeat(match[0].length);
    blanked = blanked.slice(0, match.index) + spaces + blanked.slice(match.index + match[0].length);
  }
  return blanked;
};

const asCodeUnits = (text) => text.replace(surrogatePair, '\uFFFD\uFFFD');

const standIn = (pair) => {
  if (/\p{L}/u.test(pair)) {
    return '\u00AA\u00AA';
  }
  return /\p{N}/u.test(pair) ? '\u0660\u0660' : '\uFFFD\uFFFD';
};

const byScalar = (text) => text.replace(surrogatePair, standIn);

const quote = (content, text, match) => {
  let start = match.index;
  while (start > 0 && !isWhiteSpace(text[start - 1])) {
    start--;
  }
  let end = match.index + match[0].length;
  while (end < text.length && !isWhiteSpace(text[end])) {
    end++;
  }
  return content.slice(start, end).replace(whiteSpaceRun, ' ');
};

const withinUpstream = (text, start, end) => (end > start
  ? text.slice(0, start) + blank(bareFileName, text.slice(start, end), text.slice(start, end)) + text.slice(end)
  : text);

export const find = (content, upstreamStart = 0, upstreamEnd = 0) => {
  const withoutUrls = mayHoldUrl.test(content) ? blankUrls(content) : content;
  const withoutReferences = mayHoldUpstreamReference.test(withoutUrls)
    ? blank(upstreamReference, withoutUrls, asCodeUnits(withoutUrls))
    : withoutUrls;
  const withoutSlashWords = mayHoldSlashWord.test(withoutReferences)
    ? blank(slashWord, withoutReferences, asCodeUnits(withoutReferences))
    : withoutReferences;
  const text = byScalar(withoutReferences);
  const pathText = withinUpstream(withoutSlashWords === withoutReferences ? text : byScalar(withoutSlashWords), upstreamStart, upstreamEnd);
  for (const [mayHold, regex, reason, what] of bans) {
    const read = regex === path ? pathText : text;
    const match = mayHold.test(read) && regex.exec(read);
    if (match) {
      return violation(reason, { what, quote: quote(content, read, match) });
    }
  }
  return null;
};
