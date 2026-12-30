const ESCAPED = "the $ or \\ before it changes what sh reads. Take it out, or quote it, as in speak '$'{x}";
const BRACKETED = "this check cannot tell whether a [ before it opens a subscript. Quote that [, as in speak '['{x}";
const unread = what => `this check does not read ${what}, nor what follows it. Put {x} before it, or the command in a script, as in sh speak.sh {x}`;

const REFUSED = {
  "'": 'sh expands nothing in single quotes. Write it bare or in double quotes, as in speak "{x}"',
  "\n": "sh skips a comment, so the value would be lost. Take it out of there, as in speak {x}",
  "}": "shells differ in how they read quotes in ${ }. Use {x} outside it, as in speak {x}",
  "))": "sh evaluates arithmetic. Use {x} outside it, as in speak {x}",
  "]]": "[[ ]] is not in every sh, and bash evaluates parts of it. Use [ ], as in [ -n {x} ]",
};
const EXPANSIONS = { "$(": [")"], "`": ["`"], "${": ["}"], "$((": ["))", "))"] };
const OPENERS = { "(": [")"], "((": ["))", "))"], "[[": ["]]"], "'": ["'"], '"': ['"'] };

const TOKENS = /\{(?:out|text)\}|\\(?!\{(?:out|text)\})[^]|\$\$(?:['([]|\{(?!(?:out|text)\}))?|\$\(\(?|\$\{(?!(?:out|text)\})|\$['[]|<<<?|\(\(|\w\[|\[[ \t\n]|(?<=^|[\s;|&(`])(?:case|\[\[)(?=\s)|(?<=\s)\]\]|[^]/g;
const EDGE = /^(?:\\\n|[^\\]*[ \t\n;|&(<>])?$/;
const PLACEHOLDER = /^\{(?:out|text)\}$/;

const push = (stack, ends) => ends.forEach(end => stack.push({ end, brackets: 0 }));

function readBare(stack, token, previous) {
  const top = stack.at(-1), arithmetic = top.end === "))";
  const comment = token === "#" && (EDGE.test(previous) || (previous === "`" && top.end === "`"));
  if (token === "#" && previous === ")") return "a # after )";
  if (arithmetic && (comment || /["'\n]/.test(token))) return "quotes, a comment or a line break in (( ))";
  if (token === "$'" || token === "$[") return token;
  if (token === "case" && top.end.endsWith(")")) return "case in ( )";
  if (token === ")" && top.end === "]]") return "a lone ) in [[ ]]";
  if (token === "<<" && !arithmetic) stack[0].heredoc = true;
  if (comment) push(stack, ["\n"]);
  else if (Object.hasOwn(OPENERS, token)) push(stack, token === "(" && arithmetic ? ["))"] : OPENERS[token]);
  else if (token.endsWith("[")) top.brackets++;
  else if (token === "]") top.brackets = Math.max(0, top.brackets - 1);
}

function readTicks(stack, token) {
  if (token === "`" && stack.at(-1).end === "\n" && stack.at(-2).end === "`") stack.pop();
  else if (token === "`" ? stack.at(-1).end !== "`" : /^\\[`$\\"\n]/.test(token)) return "a \\ or another backquote in backquotes";
}

function readInDefault(stack, token) {
  if (!/^\$?["']$/.test(token)) return;
  if (token === "$'" || stack.findLast(frame => frame.end !== "}").end === '"') return "quotes in ${ }";
  push(stack, [token]);
}

function read(stack, token, previous) {
  if (stack[0].heredoc && token.includes("\n")) return "a here-document";
  const unknown = stack.some(frame => frame.end === "`") && readTicks(stack, token);
  if (unknown) return unknown;
  const { end } = stack.at(-1);
  if (end === "'" || end === "\n") {
    if (token.endsWith(end)) stack.pop();
  } else if (token === "\\\n" && /\S$|^\\[^\n]/.test(previous)) return "a line that ends in \\ without a blank before it";
  else if (/^\$\$./.test(token)) return token;
  else if (token === end || (end === "))" && token === ")")) stack.pop();
  else if (Object.hasOwn(EXPANSIONS, token)) push(stack, EXPANSIONS[token]);
  else if (end === "}") return readInDefault(stack, token);
  else if (end !== '"') return readBare(stack, token, previous);
}

function refusal(stack, previous) {
  const frame = stack.findLast(({ end, brackets }) => brackets || Object.hasOwn(REFUSED, end));
  if (frame) return frame.brackets ? BRACKETED : REFUSED[frame.end];
  if (previous === "$" || previous === "\\") return ESCAPED;
}

export function shPlaces(voiceCommand) {
  const stack = [{ end: "", brackets: 0 }];
  const places = [];
  let previous = "", unknown;
  for (const { 0: token, index } of voiceCommand.matchAll(TOKENS)) {
    if (PLACEHOLDER.test(token)) {
      if (stack[0].heredoc && /(?<!<)<<(?!<)-?[ \t]*\S*$/.test(voiceCommand.slice(0, index))) unknown ??= "a here-document";
      places.push({ quoted: stack.at(-1).end === '"', why: unknown ? unread(unknown) : refusal(stack, previous) });
    } else unknown ??= read(stack, token, previous);
    previous = token;
  }
  return places;
}
