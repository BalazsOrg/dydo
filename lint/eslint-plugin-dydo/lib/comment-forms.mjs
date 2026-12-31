import { find } from './content-bans.mjs';
import { isBlank } from './dotnet-text.mjs';

const todoOpening = 'TODO(';

const todoKey = 'remove-when:';

const quirkOpening = 'QUIRK(';

const quotes = '\'"`';

const letterOrDigit = /[\p{L}\p{Nd}]/u;

const stringPrefixes = 'rRbBfFuU';

const opensQuote = (text, index) => {
  let before = index - 1;
  while (before > index - 3 && stringPrefixes.includes(text[before])) {
    before--;
  }
  return !letterOrDigit.test(text[before]);
};

const quoteEnd = (text, index) => {
  if (!quotes.includes(text[index]) || !opensQuote(text, index)) {
    return index;
  }
  for (let end = index + 1; end < text.length; end++) {
    if (text[end] === '\\') {
      end++;
    } else if (text[end] === text[index]) {
      return end;
    }
  }
  return index;
};

const closing = (text, open) => {
  let depth = 0;
  for (let index = open; index < text.length; index++) {
    if (text[index] === '(') {
      depth++;
    } else if (text[index] === ')' && --depth === 0) {
      return index;
    } else {
      index = quoteEnd(text, index);
    }
  }
  return -1;
};

const isTodo = (line) => {
  if (!line.startsWith(todoOpening) || closing(line, todoOpening.length - 1) !== line.length - 1) {
    return false;
  }
  const inside = line.slice(todoOpening.length, line.length - 1);
  return inside.startsWith(todoKey) && !isBlank(inside.slice(todoKey.length));
};

const isQuirk = (line) => {
  if (!line.startsWith(quirkOpening)) {
    return false;
  }
  const close = closing(line, quirkOpening.length - 1);
  return close > 0
    && line[close + 1] === ':'
    && !isBlank(line.slice(quirkOpening.length, close))
    && !isBlank(line.slice(close + 2));
};

export const todoOrQuirk = (lines) => {
  const text = lines.filter((line) => line.length > 0);
  if (text.length !== 1) {
    return null;
  }
  const [line] = text;
  if (isTodo(line)) {
    return { banned: find(line) };
  }
  return isQuirk(line) ? { banned: find(line, quirkOpening.length, closing(line, quirkOpening.length - 1)) } : null;
};
