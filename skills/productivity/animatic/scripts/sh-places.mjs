// Where each {out} and {text} of a voice command stands for sh, so that its value arrives there as one argument. This
// reads quotes, backslashes, $( ), backquotes and ( ), and steps over a few more. {x} in a reason is the placeholder.

const ESCAPED = "the $ or \\ before it changes what sh reads. Take it out, or quote it, as in speak '$'{x}";
const BRACKETED = "a [ before it is open, and bash may read what follows as a subscript. Quote the [, as in speak '['{x}";
const unread = what => `this check does not read ${what}, nor what follows it. Put {x} before it, or the command in a script, as in sh speak.sh {x}`;

// The frames a value may not stand in, each by the token that closes it.
const REFUSED = {
  "'": 'sh expands nothing in single quotes. Write it bare or in double quotes, as in speak "{x}"',
  "\n": "sh skips a comment, so the value would be lost. Take it out of there, as in speak {x}",
  "}": "shells differ in how they read quotes in ${ }. Use {x} outside it, as in speak {x}",
  "))": "sh evaluates arithmetic. Use {x} outside it, as in speak {x}",
  "]]": "[[ ]] is not in every sh, and bash evaluates parts of it. Use [ ], as in [ -n {x} ]",
};
// What opens them: in double quotes and out of them, and out of them only.
const EXPANSIONS = { "$(": [")"], "`": ["`"], "${": ["}"], "$((": ["))", "))"] };
const OPENERS = { "(": [")"], "((": ["))", "))"], "[[": ["]]"], "'": ["'"], '"': ['"'] };

// A \ or ${ right before a placeholder stays apart.
const TOKENS = /\{(?:out|text)\}|\\(?!\{(?:out|text)\})[^]|\$\$(?:['([]|\{(?!(?:out|text)\}))?|\$\(\(?|\$\{(?!(?:out|text)\})|\$['[]|<<<?|\(\(|\w\[|\[[ \t\n]|(?:case|\[\[)(?=[ \t\n])|(?<=[ \t\n])\]\]|[^]/g;
// What stands before a blank or a word: nothing, a blank or a joined line; and an operator too. An escaped one is text.
const BLANK = /^(?:\\\n|\[?[ \t\n])?$/;
const EDGE = /^(?:\\\n|[^\\]*[ \t\n;|&(<>])?$/;
const PLACEHOLDER = /^\{(?:out|text)\}$/;

const push = (stack, ends) => ends.forEach(end => stack.push({ end, brackets: 0 }));

const startsWord = (end, previous) => EDGE.test(previous) || (previous === "`" && end === "`");

// How many [ are open in this command.
function countBrackets(frame, token) {
  if (/^\w?\[$/.test(token)) frame.brackets++;
  if (token === "]") frame.brackets = Math.max(0, frame.brackets - 1);
  if (/^[\n;|&]$/.test(token)) frame.brackets = 0;
}

// Reads a token that stands outside quotes. Like read, gives the name of what it cannot read.
function readBare(stack, token, previous) {
  const top = stack.at(-1), arithmetic = top.end === "))";
  const starts = startsWord(top.end, previous);
  const comment = token === "#" && starts;
  if (token === "#" && previous === ")") return "a # after )";
  if (arithmetic && (comment || /["'\n]/.test(token))) return "quotes, a comment or a line break in (( ))";
  if (token === "$'" || token === "$[") return token;
  if (token === "case" && starts && top.end.endsWith(")")) return "case in ( )";
  if (token === ")" && top.end === "]]") return "a lone ) in [[ ]]";
  if (token === "<<" && !arithmetic) stack[0].heredoc = true;
  countBrackets(top, token);
  if (comment) push(stack, ["\n"]);
  else if (Object.hasOwn(OPENERS, token) && (starts || token !== "[[")) push(stack, token === "(" && arithmetic ? ["))"] : OPENERS[token]);
}

// In backquotes, sh takes one \ away and looks for the closing one before it reads the rest.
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
  } else if (token === "\\\n" && !BLANK.test(previous)) return "a line that ends in \\ without a blank before it";
  // bash reads $$( as $( too, and dash does not.
  else if (/^\$\$./.test(token)) return token;
  else if (token === end || (end === "))" && token === ")")) stack.pop();
  else if (Object.hasOwn(EXPANSIONS, token)) push(stack, EXPANSIONS[token]);
  else if (end === "}") return readInDefault(stack, token);
  else if (end !== '"') return readBare(stack, token, previous);
}

// Why the value would not arrive here as one argument, or nothing.
function refusal(stack, previous) {
  const frame = stack.findLast(({ end, brackets }) => brackets || Object.hasOwn(REFUSED, end));
  if (frame) return frame.brackets ? BRACKETED : REFUSED[frame.end];
  if (previous === "$" || previous === "\\") return ESCAPED;
}

// For each placeholder in turn: quoted, whether double quotes are open there, and why it cannot stand there, if so.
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
