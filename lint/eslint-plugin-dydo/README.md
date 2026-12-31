# eslint-plugin-dydo

dydo's own ESLint rules. The plugin carries only rules dydo wrote, for gaps no maintained plugin
fills, and its `recommended` config turns every one of them on at error. It releases with dydo, at
dydo's version.

Turn it on in a flat config (`eslint.config.js` or `eslint.config.ts`). For a project with TypeScript:

```js
import dydo from "eslint-plugin-dydo";
import parser from "@typescript-eslint/parser";

export default [
  dydo.configs.recommended,
  { ...dydo.configs.typescript, languageOptions: { parser } },
];
```

**No output does not mean that a file was checked.** ESLint reads a TypeScript file only when your
config names it, and it says nothing about the files it leaves out. `dydo.configs.typescript` names
`.ts`, `.tsx`, `.mts` and `.cts` files and needs a parser, here `@typescript-eslint/parser`.
`npx eslint --print-config <file>` answers `undefined` for a file that ESLint does not read.

`dydo.configs.recommended` alone is enough for JavaScript, and for a project whose config already
names its TypeScript files and their parser.

Adopting it includes making the project pass it, in the same change.

## Rules

- **`dydo/comment-forms`: a comment is one of dydo DR 074's allowed forms.** Every comment the
  parser exposes is `TODO(remove-when: <condition>)` on one line, `QUIRK(<upstream>): <reason>` on
  one line, a tool directive, or a JSDoc comment on the published surface. Anything else fails.
  It gives the same verdict as `Dydo.Analyzers`' DYDA001 on the cases both languages share.
  - **Tool directives:** a comment the tool reads, in the tool's own spelling and case, that the
    tool still honours with a reason after it.
    - ESLint: `eslint`, `eslint-enable`, `eslint-disable`, `eslint-disable-next-line`, `global`,
      `globals` and `exported` in a `/* */` comment; `eslint-disable-line` in a `/* */` comment on
      one line; and `eslint-disable-next-line` and `eslint-disable-line` in a `//` comment. Any
      ECMAScript whitespace may follow the directive word. `/* eslint-env */` is not one: ESLint 10
      reports it as unsupported.
    - TypeScript: `@ts-expect-error` and `@ts-ignore` at the start of a `//` comment or of a `/* */`
      comment's last line, in lowercase; and before the file's first token, `// @ts-check`,
      `// @ts-nocheck`, `/// <reference …/>` with a `path`, `types`, `lib` or
      `no-default-lib="true"` and no attribute TypeScript does not define,
      `/// <amd-module name=…/>` and `/// <amd-dependency path=…/>`; and, where the rule's
      `jsxEmitter` option is `"typescript"`, the `@jsx`, `@jsxFrag`, `@jsxImportSource` and
      `@jsxRuntime` pragmas in a `/* */` comment before the first token, in any case, that
      TypeScript applies under the file's JSX runtime (see **JSX emitter**).
    - Coverage: `istanbul`, `c8`, `v8` and `node:coverage` `ignore if`, `else`, `next`, `file`,
      `start` and `stop`, as istanbul and c8 read them.
    - Bundlers and minifiers: `#__PURE__`, `#__NO_SIDE_EFFECTS__`, `#__INLINE__`,
      `#__NOINLINE__`, `#__KEY__` and `#__MANGLE_PROP__`, with `#` or `@`, opening the comment.
    - ReSharper: `// ReSharper disable …` and `// ReSharper restore …`.
    - A shebang, which carries no reason.

    Every directive but the shebang carries a reason on its own line, after the directive, its
    arguments and ` -- `: at least one word with a letter, as in
    `// eslint-disable-next-line no-console -- the vendor shim logs`. A ` -- ` inside an argument
    value or before the directive is not a separator, except in an ESLint directive, which keeps
    ESLint's own split at its first ` -- `. A `/* */` directive whose text runs onto a second line
    fails. Comments whose tool drops them once a reason follows are not tool directives: JSX
    pragmas after the file's first token, webpack magic comments, `@vite-ignore`, source-map URLs,
    `prettier-ignore` and Node's `node:coverage enable` and `disable`.
  - **JSX emitter:** whether a leading JSX pragma with a reason is kept depends on the tool that
    emits the file's JSX, which neither its name nor its parser shows: TypeScript keeps the pragma,
    Babel drops it and falls back to its default. The `jsxEmitter` option declares it for the
    files a config entry names, and accepts only `"typescript"` or `"babel"`:

    ```js
    { files: ["src/**/*.tsx"], rules: { "dydo/comment-forms": ["error", { jsxEmitter: "typescript" }] } }
    ```

    Under `"babel"`, or with no `jsxEmitter`, every leading JSX pragma fails. Under `"typescript"`
    a pragma passes only where TypeScript applies it, which depends on the JSX runtime. The file
    settles the runtime as TypeScript does: its `@jsxRuntime`, if exactly `classic` or
    `automatic`; otherwise any `@jsxImportSource`, which selects `automatic`. Otherwise the
    `jsxRuntime` option names it, `"classic"` for the compiler's `jsx: "react"`, `"automatic"` for
    `"react-jsx"` or `"react-jsxdev"`; it is accepted only beside `jsxEmitter: "typescript"`.

    - `@jsx` and `@jsxFrag` pass only under `classic`, with a factory name as their argument.
    - `@jsxImportSource` passes unless `@jsxRuntime classic` sets the runtime.
    - `@jsxRuntime` passes only as `classic` or `automatic`; TypeScript ignores any other value.
    - A pragma the file repeats fails each time, and with two `@jsxRuntime` every JSX pragma fails:
      TypeScript applies only one of them.

    A failing pragma reports "This JSX pragma is no tool directive here", naming why: Babel drops
    it, no emitter is declared, the runtime is undeclared and the file doesn't settle it, the
    runtime ignores it, the file repeats it, or its argument is missing or one TypeScript ignores. A
    path, `file:line`, hash or time word in the pragma, its argument included, reports first; a
    missing reason reports after. With nothing declared the rule stays strict: it never passes a
    pragma the emitter might ignore.

    Both options loosen the rule for the files they match, so setting either, or widening the
    `files` they match, is a change to the project's lint config that needs Balazs and a
    `dydo guard lift` the user runs (dydo DR 075 §§9–10). A project whose tsconfig compiles
    JavaScript with `allowJs` and `jsx: "react"`, for example, declares
    `{ jsxEmitter: "typescript", jsxRuntime: "classic" }` for its `.jsx` files only under such a
    lift.
  - **Published surface:** in a file that the nearest `package.json`'s `exports` map names, a JSDoc
    comment may stand on anything that is not private and not inside a function, also a property or
    method of an object. So one on a helper the file does not export passes too, and review catches it.

    Every leaf of a conditional export names a file; a target with `*`, a folder target and a target
    without `./` name none. The comment holds at most 2 summary lines, plus one line per `@param`,
    `@returns` and `@throws`; no other block tag is allowed, `@return` and `@exception` included.
  - **Content:** paths, `file:line` references, commit hashes and the time words new, old, now,
    currently and "in a real implementation" fail inside every form. In a tool directive every
    argument is read, after the names the tool's own grammar types are masked: ESLint rule IDs, bare
    or quoted, that make up a whole item of a disable list or a key outside any brackets of an
    inline config (commas optional, as ESLint reads them); global names with a setting ESLint reads
    (`readonly`, `writable`, `off`, `true`, `false`), split on commas or whitespace as ESLint splits
    them; TypeScript module names and name-shaped attribute values other than `path`; and JSX
    factory and import-source names. The reason is read too. So `@typescript-eslint/no-explicit-any`
    and `no-new` are not prose, while `/// <reference path="./globals.d.ts" />` reports a path.

    The lint reports only clear paths:

    - `./`, `../`, `~/`, `.\` and `..\` before a name; a drive such as `C:\src`; a network path such
      as `\\server`; and names joined by a backslash, such as `dir\file`;
    - a file name with a known extension, such as `parser.ts` or `Build.props`, and a name such as
      `Dockerfile` or `Makefile`;
    - three or more parts that each start with a letter, such as `src/app/main`.

    A `file:line` is such a file name with a number after it. A commit hash is 40 hex characters, or
    7 to 39 with digits and letters mixed, no `#` before them and no `-` on either side, which is how
    colours and UUIDs are written.

    Not caught, so review catches it: a pair such as `src/app`, which looks like `TCP/IP` or
    `image/png`; an absolute path such as `/etc` or `/var/cache`, which looks like a route; a folder
    at the end of a text, such as `cache\`; a path that starts with a variable, such as
    `%TEMP%\cache`; a capitalised `.js` file such as `App.js`, which looks like `Node.js`; a
    second path straight after a URL's comma; a one-letter Windows name such as `..\a` or `lib\a`; a
    line number after any other name, such as `Widget.vue:42` or `LICENSE:10`; and a short hash
    after a `#` or beside a `-`, such as `abc1234-dirty`. DR 074 bans these too.

    Reported though it is no path: a host with two parts after it (`golang.org/x/net`), three words
    joined by slashes (`red/green/blue`), a Windows account (`DOMAIN\user`), an escape between
    letters (`foo\nbar`), a property that reads like a file (`result.json`, `component.props`), `./g`
    at the end of a regular expression, and `new` where it names the operator. Reword these.

    `owner/repo#N`, URLs with balanced parentheses and `mailto:` addresses are read as what they
    are. A `QUIRK`'s upstream may name a bare file name. A URL ends at white space, a quote, an
    angle bracket or a brace, at a square bracket outside an IPv6 host, and at a comma that an
    explicit path such as `./src` follows. Percent-encode those characters inside one.

Third-party rules worth adopting are recorded, with the line that turns each one on, in the
project's `dydo/reference/stacks/typescript.md`.
