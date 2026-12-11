# eslint-plugin-dydo

dydo's own ESLint rules. The plugin carries only rules dydo wrote, for gaps no maintained plugin
fills, and its `recommended` config turns every one of them on at error. It releases with dydo, at
dydo's version.

Turn it on in a flat config (`eslint.config.js` or `eslint.config.ts`):

```js
import dydo from "eslint-plugin-dydo";

export default [
  dydo.configs.recommended,
];
```

Adopting it includes making the project pass it, in the same change.

## Rules

- **`dydo/comment-forms`: a comment is one of dydo DR 074's allowed forms.** Every comment the
  parser exposes is `TODO(remove-when: <condition>)` on one line, `QUIRK(<upstream>): <reason>` on
  one line, a tool directive, or a JSDoc comment on the published surface. Anything else fails.
  It gives the same verdict as `Dydo.Analyzers`' DYDA001 on the cases both languages share.
  - **Tool directives:** a comment the tool reads, in the tool's own spelling and case.
    - ESLint: `eslint`, `eslint-enable`, `eslint-disable`, `eslint-disable-next-line`, `global`,
      `globals` and `exported` in a `/* */` comment; `eslint-disable-line` in a `/* */` comment on
      one line; and `eslint-disable-next-line` and `eslint-disable-line` in a `//` comment. Any
      ECMAScript whitespace may follow the directive word. `/* eslint-env */` is not one: ESLint 10
      reports it as unsupported.
    - TypeScript: `@ts-expect-error` and `@ts-ignore` at the start of a `//` comment or of a `/* */`
      comment's last line, in lowercase; and before the file's first token, `// @ts-check`,
      `// @ts-nocheck`, `/// <reference …/>`, `/// <amd-module …/>`, `/// <amd-dependency …/>`
      and the `@jsx`, `@jsxFrag`, `@jsxImportSource` and `@jsxRuntime` pragmas, in any case.
    - Babel: a line of a comment holding only `@jsx`, `@jsxFrag`, `@jsxImportSource` or
      `@jsxRuntime` and its value, anywhere in the file.
    - Coverage: `istanbul`, `c8`, `v8` and `node:coverage` `ignore if`, `else`, `next`, `file`,
      `start` and `stop`, and `/* node:coverage enable */` and `/* node:coverage disable */`.
    - Bundlers and minifiers: `#__PURE__`, `#__NO_SIDE_EFFECTS__`, `#__INLINE__`,
      `#__NOINLINE__`, `#__KEY__` and `#__MANGLE_PROP__`, with `#` or `@`, opening the comment;
      a comment of webpack magic comments only (`webpackChunkName: "name"` and its siblings); and
      `/* @vite-ignore */`.
    - Prettier: `prettier-ignore`. ReSharper: `// ReSharper disable …` and `// ReSharper restore …`.
    - A shebang.

    The directive's reason is not checked yet.
  - **Published surface:** an exported declaration, or a member of one that is not private, in a
    file that the nearest `package.json`'s `exports` map names as a concrete target. Every leaf of
    a conditional export counts; a target with `*`, a folder target and a target without `./`
    publish nothing. The JSDoc comment holds at most 2 summary lines, plus one line per `@param`,
    `@returns` (`@return`) and `@throws` (`@exception`); no other block tag is allowed.
  - **Content:** paths, `file:line` references, commit hashes and the time words new, old, now,
    currently and "in a real implementation" fail inside every form. In a tool directive only its
    reason is read, so a rule name such as `@typescript-eslint/no-explicit-any` or `no-new` is
    not prose. URLs, `mailto:` addresses and `owner/repo#N` references are not paths.

Third-party rules worth adopting are recorded, with the line that turns each one on, in the
project's `dydo/reference/stacks/typescript.md`.
