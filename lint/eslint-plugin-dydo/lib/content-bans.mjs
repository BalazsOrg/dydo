import { boundary as b, isWhiteSpace, whiteSpace, wordCharacter } from './dotnet-text.mjs';
import { violation } from './violation.mjs';

const s = `[${whiteSpace}]`;

const w = `[${wordCharacter}.-]`;

const outsideUrl = `[^${whiteSpace}<>"'()\\[\\]{},]`;

const url = new RegExp(`${b}[a-zA-Z][a-zA-Z0-9+.-]*://${outsideUrl}*|${b}[mM][aA][iI][lL][tT][oO]:${outsideUrl}*`, 'gu');

const upstreamReference = new RegExp(`(?<![\\p{L}\\p{N}_.~/\\\\-])[a-zA-Z0-9][a-zA-Z0-9-]*/[a-zA-Z0-9._-]+[#!][0-9]+${b}`, 'gu');

const fileLine = new RegExp(`${b}${w}*[a-zA-Z]${w}*:[0-9]+${b}`, 'u');

const docTags = 'summary|remarks|returns|param|typeparam|value|example|exception|see|seealso|c|code|para|list|item|term|description'
  + '|paramref|typeparamref|inheritdoc|include';

const extensions = 'cs|csproj|sln|slnx|fs|fsx|vb|razor|cshtml|ts|tsx|js|jsx|mjs|cjs|py|sh|ps1|sql|md|mdx|rst|adoc|txt|json|ya?ml|xml'
  + '|html|css|scss|toml|props|targets';

const path = new RegExp([
  `~/[^${whiteSpace}]`,
  '[\\p{L}_.-]/[\\p{L}\\p{N}_.-]',
  '\\p{N}/[\\p{L}_.-]',
  `(?<=^|[${whiteSpace}\\p{Ps}\\p{Pe}\\p{Pi}\\p{Pf}\`'"<>])/(?!(?:${docTags})>)[\\p{L}\\p{N}_.-]`,
  '[\\p{L}\\p{N}]\\\\[\\p{L}\\p{N}]',
  '\\\\\\\\[\\p{L}\\p{N}_.$-]',
  `${b}[a-zA-Z]:[\\\\/]`,
  `${b}${w}+\\.(?:${extensions})${b}`,
].join('|'), 'u');

const hash = new RegExp(`${b}(?=[a-fA-F0-9]*[0-9])(?=[a-fA-F0-9]*[a-fA-F])[a-fA-F0-9]{7,40}${b}`, 'u');

const caseless = (word) => word.replace(/[a-z]/gu, (letter) => `[${letter}${letter.toUpperCase()}]`);

const timeWord = new RegExp(
  `${b}(?:${['new', 'old', 'now', 'currently'].map(caseless).join('|')})${b}`
    + `|${b}${['in', 'a', 'real', 'implementation'].map(caseless).join(`${s}+`)}${b}`,
  'u');

const bans = [
  [fileLine, 'file-line', 'a file:line reference'],
  [path, 'path', 'a path'],
  [hash, 'hash', 'a commit hash'],
  [timeWord, 'time-word', 'a time word'],
];

const whiteSpaceRun = new RegExp(`${s}+`, 'gu');

const surrogatePair = /[\uD800-\uDBFF][\uDC00-\uDFFF]/g;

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

export const find = (content) => {
  const withoutUrls = blank(url, content, asCodeUnits(content));
  const text = byScalar(blank(upstreamReference, withoutUrls, asCodeUnits(withoutUrls)));
  for (const [regex, reason, what] of bans) {
    const match = regex.exec(text);
    if (match) {
      return violation(reason, { what, quote: quote(content, text, match) });
    }
  }
  return null;
};
