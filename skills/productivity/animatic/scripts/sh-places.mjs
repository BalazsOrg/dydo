// How each {out} and {text} of a voice command stands for sh. A variable holds the value and an expansion takes the
// placeholder's place, which sh does not read as code. What is left to find is whether double quotes are open there,
// and whether sh, or one of the PROGRAMS, would lose the value or run it. {x} in a reason is the placeholder.

const HEREDOC = "a here-document reads by rules of its own. Put {x} before the <<, or pipe it in, as in printf %s {x} | speak";
const SINGLE = 'sh expands nothing in single quotes. Write it bare or in double quotes, as in speak "{x}"';
const EVALUATED = "sh runs a command that stands in arithmetic or a subscript. Use it outside, as in speak {x}";
const ESCAPED = "the $ or \\ before it changes what sh reads. Quote that, as in speak '$'{x}";
const STARTED = "sh would start it as a program. Name the program first, as in speak {x}";
const BRACKETS = "bash evaluates parts of [[ ]]. Use [ ], as in [ -n {x} ]";
const TRAP = "sh runs what trap is given. Keep it in a variable, as in V={x}; trap 'rm \"$V\"' EXIT";
const EVAL = "eval runs its words as code. Leave it out, as in speak {x}";
const SPECIAL = "sh can run a command that stands there. Use a plain variable instead, as in V={x}";
const INDIRECT = "${!name}, ${name@P} and declare -a, -A, -i or -n can run what a variable holds. Use plain variables, as in V={x}";
const HIDDEN = "a line continuation after $, < or ( hides what sh reads there. Join the lines";
const SSH = "ssh hands its words, and with no command its stdin, to a shell on the other machine. Send the line on stdin to a command there, as in ssh voicebox speak > {out}.mp3";
const runsIt = (what, name, way) => `${name} may run ${what} as code until it is given a script file or whole code. Give that first, as in ${way}`;

// A script file, code or a command: no option, and not the program's own stdin.
const WORD = "(?![-+<]|/dev/|/proc/)\\S+ ";
const code = option => `(${option}) ${WORD}`;
// Code that a later option of the same kind adds to.
const codes = option => `${code(option)}(?!(?:.* )?(?:${option})\\S*(?: \\S*)?$)`;
// Matches the words after a program's name once they give it what it runs. An unknown option never matches.
const given = (options, ...runs) => new RegExp(`^(?:(?:${options}) )*(?:${runs.join("|")})`);
// The name alone, after a folder, or as what $( ) or a variable's default gives.
const named = names => new RegExp(`^(?:(?:\\$\\(|\`)\\S*_|[^\\s=]*(?:[/{$]|:-))?(?:${names})[)}\`]?$`);

const SHELL = named("(?:ba|a|da|k|z)?sh|\\$\\{?(?:SHELL|BASH|0)");
const FLOCK = named("flock");
const PROGRAMS = [
  [SHELL, given("-[^\\WcosO]+|-[^\\Wcs]*[oO] \\S+|--(?:login|norc|noprofile|posix)", code("-[^\\WosO]*c[^\\WosO]*"), WORD), "sh -c 'speak \"$1\"' sh {x}"],
  [named("python[\\d.]*"), given("-[^\\WcimWX]+|-[^\\Wcim]*[WX] ?\\S+", code("-[^\\WiWX]*[cm]"), WORD), "python3 speak.py {x}"],
  [named("node|nodejs"), given("-[rC] \\S+|--(?:no|enable)-\\S+|--(?!eval|print)[\\w-]+=\\S*", codes("-pe?|-e|--eval|--print") + "(?!(?:.* )?-(?:-interactive|\\w*i) )", WORD), "node speak.mjs {x}"],
  [named("perl[\\d.]*"), given("-[^\\WeEIM]+(?:\\.\\w+)?|-[IM] ?\\S+|-F\\S+", codes("-[^\\WIM]*[eE]"), WORD), "perl speak.pl {x}"],
  [FLOCK, given("-[^\\WcwE]+|-[^\\Wc]*[wE] ?\\S+|--(?!com)[\\w-]+=\\S*", `(?!-)\\S+ ${WORD}`), "flock lock speak {x}"],
  [named("ssh"), given("-[^\\WBbcDEeFIiJLlmOoPpQRSWw]+|-\\w*?[BbcDEeFIiJLlmOoPpQRSWw] ?\\S+", `(?!-)\\S+ ${WORD}`)],
];
// Before a name that is only looked up, or is an option of rsync.
const MENTION = /(?:^| )(?:command -[vV]|type|which|rsync(?: .*)?) $/;

const plain = word => word.replace(/["'\\]/g, "");
const solid = word => plain(word).replace(/\s+/g, "_");

// Why a program may run the value, or its stdin. has: the words after its name give it what it runs.
function refusedByProgram({ name, way, has, after, stdin, xargs }) {
  if (!way) return has && stdin && !xargs ? undefined : SSH;
  if (has) return xargs ? `xargs makes words for ${name} of its input, which may run them. Give the value as an argument, as in ${way}` : undefined;
  // With - or -s --, the script is on stdin and the rest are its arguments.
  if (stdin || !/^(?:-|-s --) /.test(after)) return runsIt(stdin ? "the line on its stdin" : "it", name, way);
}

// The same for each of the PROGRAMS among words. The value stands after them, in a word that begins with last.
function runs(words, last, stdin) {
  const texts = words.map(solid);
  let end = texts.length;
  for (let at = 0; at < texts.length && at <= end; at++) {
    const name = texts[at];
    const [, whole, way] = PROGRAMS.find(([names]) => names.test(name)) ?? [];
    if (!whole || MENTION.test(texts.slice(0, at).join(" ") + " ") || (stdin && FLOCK.test(name))) continue;
    const after = at === end ? "" : [...texts.slice(at + 1), solid(last)].join(" ");
    const has = whole.exec(after);
    const why = refusedByProgram({ name, way, has, after, stdin, xargs: stdin && texts.includes("xargs") });
    if (why) return why;
    // What follows a shell's code are that code's arguments, not the code's words.
    if (has?.[1] && SHELL.test(name)) end = at + has[0].trim().split(" ").length;
  }
}

const KEYWORDS = new Set(["!", "{", "}", "if", "then", "elif", "else", "while", "until", "do"]);
const PREFIXES = new Set(["builtin", "command", "coproc", "env", "exec", "nice", "nohup", "setsid", "sudo", "time", "timeout", "xargs"]);
const ASSIGNMENT = /^\w+(?:\[[^\]]*\])?\+?=/;
const REDIRECTION = /^\d*[<>][<>&|]*(?!\()/;

// A command's words from its name on, past keywords, assignments and programs that only start another. The name
// comes without what expands in it, which may be empty.
function command(words) {
  let prefixed = false;
  for (let at = 0; at < words.length; at++) {
    const word = plain(words[at]);
    if (prefixed && word === "-a") at++;
    else if (PREFIXES.has(word.split("/").at(-1))) prefixed = true;
    else if (!KEYWORDS.has(words[at]) && !ASSIGNMENT.test(words[at]) && !(prefixed && /^[-\d]/.test(word))) {
      return [word.replace(/\$\(.*\)|`.*`|\$\{[^}]*\}|\$\w+/g, ""), ...words.slice(at + 1).map(plain)];
    }
  }
  return [];
}

const declares = name => /^(?:declare|typeset|local|export|readonly)$/.test(name);

// Builtins that evaluate a word they are given. -v, and wait's -p, name a variable, whose subscript bash evaluates.
function evaluates([name, ...rest], word) {
  if (/^(?:printf|test|\[|wait)$/.test(name)) return [...rest, word].some(item => (name === "wait" ? /^-\w*p/ : /^-v/).test(item));
  return declares(name) ? !ASSIGNMENT.test(word) : /^(?:alias|compgen|getopts|let|mapfile|read|readarray|unset)$/.test(name);
}

function refusedByCommand({ words, word, file, brackets }) {
  if (brackets) return BRACKETS;
  // The file of a redirection, the text of <<<, or what <( ) and >( ) hold.
  if (file || REDIRECTION.test(word) || /^[<>]\(/.test(word)) return;
  if (/(?:^|\/)\w*\[[^\]]*$/.test(word)) return EVALUATED;
  const called = command(words);
  if (!called.length && !ASSIGNMENT.test(word)) return STARTED;
  if (called[0] === "trap") return TRAP;
  if (/^(?:BASH_ENV|ENV|PS\d|PROMPT_COMMAND)=/.test(plain(word)) || evaluates(called, plain(word))) return SPECIAL;
  return runs(words, word, false);
}

// What makes the whole command unfit for a value, wherever its placeholders stand. The line is always on its stdin.
function unfit({ words, heredoc }) {
  const [name, ...rest] = command(words);
  if (name === "eval") return EVAL;
  if (declares(name) && rest.some(item => /^-\w*[aAin]/.test(item))) return INDIRECT;
  if (/^(?:source|\.)$/.test(name) && /^(?:<|\/dev\/|\/proc\/)/.test(rest[0])) return runsIt("the line on its stdin", name, "sh speak.sh {x}");
  if (heredoc) return;
  // ssh joins its words, and a shell on the other machine splits them.
  return runs(words.some(word => /(?:^|\/)ssh$/.test(word)) ? words.flatMap(word => plain(word).split(/[\s;|&()]+/)) : words, "", true);
}

// What sh reads as one. A \ or ${ right before a placeholder stays apart, so that the placeholder is found.
const TOKENS = /\{(?:out|text)\}|\\\n|\\(?!\{(?:out|text)\})[\s\S]|\$\(\(|\$\(|\$\{(?!(?:out|text)\})|\$\[|\$'|<<<?|\(\(|[\s\S]/g;
const PLACEHOLDER = /^\{(?:out|text)\}$/;

const shell = (end, groups = false, words = []) => ({ mode: "sh", end, groups, words, word: "", file: false, heredoc: false, brackets: false, cases: 0 });
const holder = stack => stack.findLast(frame => frame.mode === "sh");

// Substitutions and expansions open alike in a word and inside double quotes.
function opens(stack, token) {
  if (token === "$(" || token === "`") stack.push(shell(token === "`" ? "`" : ")"));
  else if (token === "${") stack.push({ mode: "param", text: "" });
  else if (token === "$((" || token === "$[") stack.push({ mode: "arithmetic", depth: token.length - 1 });
  else return false;
  return true;
}

function endWord(frame) {
  const { word, file } = frame;
  if (!word) return;
  frame.word = "";
  frame.file = /^\d*[<>&|]+$/.test(word);
  if (file || REDIRECTION.test(word)) return;
  if (word === "]]") frame.brackets = false;
  else if (!command(frame.words).length) {
    frame.cases += (word === "case") - (word === "esac");
    frame.brackets ||= word === "[[";
  }
  frame.words.push(word);
}

function endCommand(frame, stack) {
  endWord(frame);
  stack[0].why ??= unfit(frame);
  Object.assign(frame, { words: [], file: false, heredoc: false });
}

// A bracket ends, unless it ends a pattern of a case. What a substitution holds joins the word it stands in.
function close(frame, stack) {
  endWord(frame);
  if (frame.cases > 0 || !frame.end) return endCommand(frame, stack);
  stack.pop();
  if (!frame.groups) holder(stack).word += frame.words.join(" ") + frame.end;
  // f() begins a function, so what follows is a command of its own.
  else if (!frame.words.length) endCommand(stack.at(-1), stack);
  endCommand(frame, stack);
}

function redirect(frame, stack, token) {
  if (!/^\d*[<>&]*$/.test(frame.word)) endWord(frame);
  if (token === "<<") {
    frame.heredoc = !frame.word;
    stack[0].inHeredoc = true;
  }
  frame.word += token;
}

// <( ) and >( ) put a file in the command's word, as $( ) puts text there. x=( ) holds words, and a bare ( groups.
function bracket(frame, stack, token) {
  const substitutes = /[<>]$/.test(frame.word), list = frame.word.endsWith("=");
  if (substitutes) frame.word += token;
  else endWord(frame);
  stack.push(token === "((" ? { mode: "arithmetic", depth: 2 } : shell(")", !substitutes, list ? ["="] : []));
}

const QUOTES = { "'": "single", "$'": "ansi", '"': "double" };

const OPERATORS = [
  [/^[ \t]$/, endWord],
  [/^[\n;]$/, endCommand],
  [/^[|&]$/, (frame, stack, token) => (/[<>]$/.test(frame.word) ? redirect : endCommand)(frame, stack, token)],
  [/^(?:>|<{1,3})$/, redirect],
  [/^\(\(?$/, bracket],
];

const READ = {
  sh(stack, token, frame) {
    if (token === "\\\n") return;
    if (token === (frame.end ?? ")")) return close(frame, stack);
    const operator = OPERATORS.find(([shape]) => shape.test(token))?.[1];
    if (operator) return operator(frame, stack, token);
    if (token === "#" && !frame.word) return stack.push({ mode: "comment" });
    frame.word += token;
    if (Object.hasOwn(QUOTES, token)) stack.push({ mode: QUOTES[token] });
    else opens(stack, token);
  },
  comment(stack, token) {
    if (!token.endsWith("\n") && !(token === "`" && stack.at(-2).end === "`")) return;
    stack.pop();
    READ.sh(stack, token.at(-1), stack.at(-1));
  },
  double: (stack, token) => token === '"' ? stack.pop() : opens(stack, token),
  single: (stack, token) => token.endsWith("'") && stack.pop(),
  ansi: (stack, token) => token === "'" && stack.pop(),
  param(stack, token, frame) {
    if (token === "}") stack.pop();
    else if (token === '"') stack.push({ mode: "double" });
    // Inside double quotes a ' is a character here.
    else if (token === "'" && around(stack).mode !== "double") stack.push({ mode: "single" });
    else if (!opens(stack, token)) frame.text += token;
  },
  arithmetic(stack, token, frame) {
    frame.depth += (token.match(/[([]/g)?.length ?? 0) - (token.match(/[)\]]/g)?.length ?? 0);
    if (frame.depth <= 0) stack.pop();
  },
};

const around = stack => stack.findLast(frame => frame.mode !== "param");

// ${name:offset} and ${name[subscript]} are arithmetic too.
const OFFSET = /^[\w@*]+(?:\[[^\]]*\])?:(?![-=?+])|^[#!]?\w+\[[^\]]*$/;
const inArithmetic = frame => frame.mode === "arithmetic" || (frame.mode === "param" && OFFSET.test(frame.text));

// Why no expansion may stand here, or nothing.
function refusal(stack, previous) {
  if (stack[0].inHeredoc) return HEREDOC;
  if (stack.at(-1).mode === "comment") return;
  // What a substitution gives is a word of the command around it, so each such command is looked at too.
  const why = stack.filter((frame, at) => frame.mode === "sh" && !stack[at + 1]?.groups).map(refusedByCommand).findLast(Boolean);
  if (why) return why;
  if (stack.some(frame => frame.mode === "single" || frame.mode === "ansi")) return SINGLE;
  if (stack.some(inArithmetic)) return EVALUATED;
  if (previous === "$" || previous === "\\") return ESCAPED;
}

// For each placeholder in turn: quoted, whether double quotes are open there, and why it cannot stand there, if so.
export function shPlaces(voiceCommand) {
  const stack = [shell()];
  const places = [];
  let previous = "";
  for (const [token] of voiceCommand.matchAll(TOKENS)) {
    const top = stack.at(-1);
    if (PLACEHOLDER.test(token)) places.push({ why: refusal(stack, previous), quoted: around(stack).mode === "double" });
    // A quoted part belongs to the word it stands in.
    if (PLACEHOLDER.test(token) || (top.mode !== "sh" && top.mode !== "comment")) holder(stack).word += token;
    if (!PLACEHOLDER.test(token)) READ[top.mode](stack, token, top);
    if (token !== "\\\n") previous = token;
  }
  for (const frame of stack.filter(({ mode }) => mode === "sh")) endCommand(frame, stack);
  if (/\$\{(?:![A-Za-z_]|\w+@P)/.test(voiceCommand)) stack[0].why ??= INDIRECT;
  if (/[$<(]\\\n/.test(voiceCommand)) stack[0].why ??= HIDDEN;
  return places.map(({ why, quoted }) => ({ quoted, why: why ?? stack[0].why }));
}
