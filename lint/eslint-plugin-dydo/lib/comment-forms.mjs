import { isBlank } from './dotnet-text.mjs';

const todoOpening = 'TODO(';

const todoKey = 'remove-when:';

const quirkOpening = 'QUIRK(';

const closing = (text, open) => {
  let depth = 0;
  for (let index = open; index < text.length; index++) {
    if (text[index] === '(') {
      depth++;
    } else if (text[index] === ')' && --depth === 0) {
      return index;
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

export const isTodoOrQuirk = (lines) => {
  const text = lines.filter((line) => line.length > 0);
  return text.length === 1 && (isTodo(text[0]) || isQuirk(text[0]));
};
