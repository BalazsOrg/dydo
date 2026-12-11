export const whiteSpace = '\\t-\\r \\x85\\xa0\\u1680\\u2000-\\u200a\\u2028\\u2029\\u202f\\u205f\\u3000';

export const wordCharacter = '\\p{L}\\p{Mn}\\p{Nd}\\p{Pc}';

const boundaryCharacter = `[${wordCharacter}\\u200c\\u200d]`;

export const boundary = `(?:(?<=${boundaryCharacter})(?!${boundaryCharacter})|(?<!${boundaryCharacter})(?=${boundaryCharacter}))`;

const edges = new RegExp(`^[${whiteSpace}]+|[${whiteSpace}]+$`, 'gu');

const blankOnly = new RegExp(`^[${whiteSpace}]*$`, 'u');

export const trim = (text) => text.replace(edges, '');

export const isBlank = (text) => blankOnly.test(text);

export const isWhiteSpace = (character) => blankOnly.test(character);
