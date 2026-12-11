import { trim } from './dotnet-text.mjs';

const lineBreak = /\r\n|[\r\n\u2028\u2029]/u;

export const fullText = (comment) => {
  if (comment.type === 'Line') {
    return `//${comment.value}`;
  }
  return comment.type === 'Block' ? `/*${comment.value}*/` : `#!${comment.value}`;
};

const isTripleSlash = (text) => text.startsWith('///') && text[3] !== '/';

export const isDoc = (comment) =>
  comment.type === 'Block' && comment.value.startsWith('*') && comment.value.length > 1 && !'/*'.includes(comment.value[1]);

const withoutDecoration = (line) => {
  const trimmed = trim(line);
  return trim(trimmed.startsWith('*') ? trimmed.slice(1) : trimmed);
};

const blockLines = (text) => {
  const start = text.startsWith('/**') && text.length > 3 && text[3] !== '/' ? 3 : 2;
  return text.slice(start, Math.max(start, text.length - 2)).split(lineBreak).map(withoutDecoration);
};

export const lines = (comment) => {
  const text = fullText(comment);
  if (comment.type === 'Line') {
    return [trim(text.slice(isTripleSlash(text) ? 3 : 2))];
  }
  return blockLines(text);
};
