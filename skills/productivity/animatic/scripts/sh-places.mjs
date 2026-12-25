// How each {out} and {text} of a voice command stands for sh. The value is never written into the command: a
// variable holds it and an expansion takes the placeholder's place, and sh does not read what an expansion gives
// as code. What is left to find is whether double quotes are open there, so that the value stays one argument, and
// whether something there would drop the value or read it once more.

// What sh reads as one. A \ or ${ right before a placeholder stays apart, so that the placeholder is found.
const TOKENS = /\{(?:out|text)\}|\\\n|\\(?!\{(?:out|text)\})[\s\S]|\$\(\(|\$\(|\$\{(?!(?:out|text)\})|\$\[|\$'|<<<|<<|\(\(|;;|\|\||\|&|[\s\S]/g;
const PLACEHOLDER = /^\{(?:out|text)\}$/;

const shell = (end, subshell = false) => ({ mode: "sh", end, subshell, words: [], word: "", cases: 0 });
const holder = stack => stack.findLast(frame => frame.mode === "sh");

// Substitutions and expansions open alike in a word and inside double quotes.
function opens(stack, token) {
  if (token === "$(" || token === "`") stack.push(shell(token === "`" ? "`" : ")"));
  else if (token === "${") stack.push({ mode: "param", text: "" });
  else if (token === "$((") stack.push({ mode: "arithmetic", depth: 2 });
  else if (token === "$[") stack.push({ mode: "arithmetic", depth: 1 });
  else return false;
  return true;
}

// ---------------------------------------------------------------- words and commands

const KEYWORDS = new Set(["!", "{", "}", "if", "then", "elif", "else", "while", "until", "do"]);
// Programs that run the command their arguments name.
const WRAPPERS = new Set(["builtin", "busybox", "command", "coproc", "doas", "env", "exec", "ionice", "nice", "nohup", "setsid", "stdbuf",
  "sudo", "time", "timeout", "xargs"]);
const ASSIGNMENT = /^\w+(?:\[[^\]]*\])?\+?=/;
const REDIRECTION = /^\d*(?:[<>]|&>)[<>&|]*/;

const plain = word => word.replace(/["'\\]/g, "");
const base = word => plain(word ?? "").split("/").at(-1);

// The words from the command's name on: keywords, assignments and redirections may stand before it.
function command(words) {
  let at = 0;
  for (; at < words.length; at++) {
    const redirection = REDIRECTION.exec(words[at])?.[0];
    if (redirection) at += redirection === words[at] ? 1 : 0;
    else if (!KEYWORDS.has(words[at]) && !ASSIGNMENT.test(words[at])) break;
  }
  return words.slice(at);
}

// ...and past the programs that only run it.
function program(words) {
  let rest = command(words);
  while (WRAPPERS.has(base(rest[0]))) {
    rest = command(rest.slice(1));
    while (/^(?:-|\d|\{\}$)/.test(rest[0] ?? "")) rest = command(rest.slice(1));
  }
  return rest;
}

// Each interpreter with the option that hands it code.
const CODE_OPTIONS = [
  [/^(?:(?:ba|da|z|k|a|c|tc|fi)?sh|\$\{?(?:SHELL|BASH)\}?)$/, /^-[a-z]*c$/],
  [/^python[\d.]*$/, /^-[A-Za-z]*c$/],
  [/^(?:node|nodejs|bun)$/, /^(?:-[a-z]*[ep]|--eval=?|--print=?)$/],
  [/^perl[\d.]*$/, /^-[A-Za-z]*[eE]$/],
  [/^(?:ruby|lua|Rscript|osascript)[\d.]*$/, /^-[a-z]*e$/],
  [/^php[\d.]*$/, /^-r$/],
  [/^(?:pwsh|powershell)(?:\.exe)?$/, /^-(?:c|command|Command)$/],
  [/^(?:flock|runuser|script|sg|su)$/, /^(?:-c|--command)$/],
];
// awk and sed take their program as the first word that is no option, unless an option gave it.
const PROGRAM_WORD = [[/^[gmn]?awk$/, /^-[Fvf]$/], [/^g?sed$/, /^-[ef]$/]];

// Whether word, the one being read, is where the code an interpreter is given goes.
function isScript(after, option, word) {
  if (option.test(plain(word))) return true;
  const at = after.findIndex(item => option.test(plain(item)));
  // A word that no option can have as its value names a script, and the options after it are the script's.
  const script = after.findIndex((item, i) => !item.startsWith("-") && !after[i - 1]?.startsWith("-"));
  if (at >= 0 && (script < 0 || at < script)) return after.slice(at + 1).every(item => item.startsWith("-"));
  // Nothing but options before a substituted file or the input it is given: that is its code.
  const input = word.startsWith("<(") ? after.length : after.indexOf("<<<");
  return input >= 0 && after.slice(0, input).every(item => /^[-<]/.test(item));
}

function isProgram(after, takes, word) {
  let given = false;
  for (let at = 0; at < after.length; at++) {
    if (takes.test(after[at])) {
      if (at === after.length - 1) return after[at] === "-e";
      given ||= /^-[ef]$/.test(after[at++]);
    } else if (!after[at].startsWith("-")) return false;
  }
  return !given && !word.startsWith("-");
}

const interpreted = (words, word) => words.some((item, at) => {
  const name = base(item), after = words.slice(at + 1);
  return CODE_OPTIONS.some(([known, option]) => known.test(name) && isScript(after, option, word))
    || PROGRAM_WORD.some(([known, takes]) => known.test(name) && isProgram(after, takes, word));
});

// A shell or interpreter at the end of a pipe, given no script of its own, runs what the pipe brings.
function runsItsInput(words) {
  const [name, ...rest] = program(words);
  const given = rest.filter((item, at) => !REDIRECTION.test(item) && !/^\d*[<>&|]+$/.test(rest[at - 1] ?? "") && !/^(?:-|\/dev\/stdin$)/.test(item));
  if (base(name) === "ssh") return given.length < 2;
  if (/^(?:source|\.)$/.test(name)) return rest.includes("/dev/stdin");
  if (/^(?:at|batch)$/.test(base(name))) return true;
  // make, awk and sed run a program read with -f from the pipe.
  if (/^(?:g?make|[gmn]?awk|g?sed)$/.test(base(name))) return rest.some((item, at) => item === "-f" && /^(?:-|\/dev\/stdin)$/.test(rest[at + 1] ?? ""));
  // xargs puts what the pipe brings into the command it starts, and parallel reads it as commands.
  const names = words.map(base);
  if (names.includes("parallel") || (names.includes("xargs") && names.some(item => CODE_OPTIONS.some(([known]) => known.test(item))))) return true;
  return !given.length && CODE_OPTIONS.some(([known]) => known.test(base(name)));
}

// Builtins that evaluate a word they are given, and programs that hand it to a shell.
function evaluated(words, word) {
  const [name, ...rest] = program(words);
  if (/^(?:BASH_ENV|ENV|PS\d|PROMPT_COMMAND)=/.test(word)) return true;
  if (/^(?:compgen|eval|getopts|let|mapfile|parallel|read|readarray|ssh|trap|unset|watch|\[\[)$/.test(base(name))) return true;
  if (/^(?:source|\.)$/.test(name) && (word.startsWith("<(") || rest.includes("<<<"))) return true;
  // -v and wait's -p name a variable, whose subscript bash evaluates.
  if (/^(?:printf|test|wait|\[)$/.test(name) && /^-[vp]/.test(word)) return true;
  if (/^(?:declare|typeset|local|export|readonly)$/.test(name)) return !ASSIGNMENT.test(word) || rest.some(item => /^-[a-z]*[in]/.test(item));
  return (/^(?:printf|test|\[)$/.test(name) && rest.includes("-v")) || (name === "wait" && rest.includes("-p"));
}

// Whether the word being read would be the name of the program that runs.
function namesProgram({ words, word }) {
  if (/^-exec(?:dir)?$|^-ok$/.test(words.at(-1) ?? "")) return true;
  // An assignment, a redirection, or the file a redirection names.
  if (ASSIGNMENT.test(word) || REDIRECTION.test(word) || /^\d*[<>&|]+$/.test(words.at(-1) ?? "")) return false;
  return !program(words).length;
}

// ---------------------------------------------------------------- reading

function endWord(frame) {
  if (!frame.word) return;
  if (!command(frame.words).length) {
    if (frame.word === "case") frame.cases++;
    if (frame.word === "esac") frame.cases--;
  }
  frame.words.push(frame.word);
  frame.word = "";
}

function endCommand(frame, stack) {
  endWord(frame);
  // A group that a pipe feeds hands that input to each command in it.
  if ((frame.piped || frame.fedGroup) && runsItsInput(frame.words)) stack[0].fed = true;
  frame.piped = false;
  frame.words = [];
}

// A ) ends the bracket that is open, unless it ends a pattern of a case.
function close(frame, stack) {
  endWord(frame);
  if (frame.cases > 0 || frame.end !== ")") return endCommand(frame, stack);
  stack.pop();
  // f() begins a function, so what follows is a command of its own.
  if (frame.subshell && !frame.words.length) return endCommand(stack.at(-1), stack);
  endCommand(frame, stack);
}

function redirect(frame, token) {
  if (!/^\d*[<>&]*$/.test(frame.word)) endWord(frame);
  frame.word += token;
}

function pipe(frame, stack) {
  endCommand(frame, stack);
  frame.piped = true;
}

const OPERATORS = {
  " ": frame => endWord(frame),
  "\t": frame => endWord(frame),
  "\n": endCommand,
  ";": endCommand,
  ";;": endCommand,
  "||": endCommand,
  "|": pipe,
  "|&": pipe,
  "&": (frame, stack) => /[<>]$/.test(frame.word) ? redirect(frame, "&") : endCommand(frame, stack),
  "<": frame => redirect(frame, "<"),
  ">": frame => redirect(frame, ">"),
  "<<<": frame => {
    endWord(frame);
    frame.words.push("<<<");
  },
  "<<": (frame, stack) => {
    endWord(frame);
    stack[0].heredoc = true;
  },
  "(": (frame, stack) => {
    // <( ) and >( ) put a file in the command's word, as $( ) puts text there. A bare ( only groups.
    const substitutes = /[<>]$/.test(frame.word);
    if (substitutes) frame.word += "(";
    else endWord(frame);
    stack.push({ ...shell(")", !substitutes), fedGroup: !substitutes && (frame.piped || frame.fedGroup) });
  },
  "((": (frame, stack) => {
    endWord(frame);
    stack.push({ mode: "arithmetic", depth: 2 });
  },
  ")": close,
};

const QUOTES = { "'": "single", "$'": "ansi", '"': "double" };

const READ = {
  sh(stack, token, frame) {
    if (token === "\\\n") return;
    if (token === "`" && frame.end === "`") return stack.pop();
    if (Object.hasOwn(OPERATORS, token)) return OPERATORS[token](frame, stack);
    if (token === "#" && !frame.word) return stack.push({ mode: "comment" });
    frame.word += token;
    if (Object.hasOwn(QUOTES, token)) stack.push({ mode: QUOTES[token] });
    else opens(stack, token);
  },
  comment(stack, token) {
    if (token.endsWith("\n")) {
      stack.pop();
      endCommand(stack.at(-1), stack);
    } else if (token === "`" && stack.at(-2).end === "`") stack.splice(-2);
  },
  double(stack, token) {
    if (token === '"') stack.pop();
    else opens(stack, token);
  },
  single(stack, token) {
    if (token.endsWith("'")) stack.pop();
  },
  ansi(stack, token) {
    if (token === "'") stack.pop();
  },
  param(stack, token, frame) {
    if (token === "}") stack.pop();
    else if (token === '"') stack.push({ mode: "double" });
    // Inside double quotes a ' is a character here.
    else if (token === "'" && stack.findLast(item => item.mode !== "param").mode !== "double") stack.push({ mode: "single" });
    else if (!opens(stack, token)) frame.text += token;
  },
  arithmetic(stack, token, frame) {
    frame.depth += (token.match(/[([]/g)?.length ?? 0) - (token.match(/[)\]]/g)?.length ?? 0);
    if (frame.depth <= 0) stack.pop();
  },
};

// ---------------------------------------------------------------- the placeholders

// ${name:offset} and ${name[subscript]} are arithmetic too.
const ARITHMETIC = /^[\w@*]+(?:\[[^\]]*\])?:(?![-=?+])|^[#!]?\w+\[[^\]]*$/;
const inArithmetic = frame => frame.mode === "arithmetic" || (frame.mode === "param" && ARITHMETIC.test(frame.text));

// Why no expansion may stand here, or nothing.
function refusal(stack, previous) {
  if (stack[0].heredoc) return "a here-document reads what it holds by rules of its own";
  if (stack.some(frame => frame.mode === "single" || frame.mode === "ansi")) return "sh expands nothing inside single quotes";
  if (stack.some(inArithmetic)) return "sh evaluates what arithmetic is given";
  if (previous === "$" || previous === "\\") return "the $ or \\ right before it would change what sh reads";
  if (stack.at(-1).mode === "comment") return;
  // What a substitution gives is a word of the command around it, so each such command is looked at too.
  const commands = stack.filter(frame => frame.mode === "sh");
  for (let at = commands.length - 1; at >= 0; at--) {
    const why = !commands[at + 1]?.subshell && refusedByCommand(commands[at]);
    if (why) return why;
  }
}

function refusedByCommand(frame) {
  if (/(?:^|\/)\w+\[[^\]]*$/.test(frame.word)) return "sh evaluates what stands in a subscript";
  if (namesProgram(frame)) return "it would be run as the name of a program";
  if (evaluated(frame.words, frame.word) || interpreted(frame.words, frame.word)) return "what stands there is run as code";
}

function placed(stack, previous) {
  const why = refusal(stack, previous);
  if (why) return { why };
  return { quoted: stack.findLast(frame => frame.mode !== "param").mode === "double" };
}

// What makes the whole command unfit for a value, wherever its placeholders stand.
const UNFIT = [
  [/(?:^|[\s;&|(`{])eval(?=\s)/, "the command uses eval, which runs its words as code"],
  [/(?:^|[\s;&|(`{])(?:declare|typeset|local)\s+-[a-z]*i/, "the command declares an integer, so sh evaluates what it is given"],
  [/\$\{![A-Za-z_]/, "the command reads a variable by name, which evaluates a subscript in that name"],
  [/[$<(]\\\n/, "a line continuation right after $, < or ( hides what sh reads there"],
];

// For each placeholder in turn: {quoted}, whether double quotes are open there, or {why} it cannot stand there.
export function shPlaces(voiceCommand) {
  const stack = [shell()];
  const places = [];
  let previous = "";
  for (const [token] of voiceCommand.matchAll(TOKENS)) {
    const top = stack.at(-1);
    if (PLACEHOLDER.test(token)) {
      places.push(placed(stack, previous));
      holder(stack).word += token;
    } else {
      // A quoted part belongs to the word it stands in.
      if (top.mode !== "sh" && top.mode !== "comment") holder(stack).word += token;
      READ[top.mode](stack, token, top);
    }
    if (token !== "\\\n") previous = token;
  }
  for (const frame of stack) if (frame.mode === "sh") endCommand(frame, stack);
  const why = stack[0].fed ? "a pipe in the command runs its input as code" : UNFIT.find(([shape]) => shape.test(voiceCommand))?.[1];
  return why ? places.map(() => ({ why })) : places;
}
