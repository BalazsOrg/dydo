---
area: reference
type: reference
---

# TypeScript Stack Record

Lint rules for TypeScript and JavaScript projects, and for the CSS beside them. Adopting a rule
includes making the project pass it, in the same change: the change that turns a rule on fixes
every violation it reports. [Stack Records](./_stacks.md) says how an entry is written.

The ESLint lines go in the flat config, `eslint.config.js` (or `.mjs`, `.ts`); a rule line goes in
the `rules` of a config object in its exported array. The stylelint lines go in `.stylelintrc.json`.

## Tools

### typescript-eslint

- **Registry:** npm, `typescript-eslint`.
- **Add it:** in the ESLint config:

  ```js
  import tseslint from "typescript-eslint";
  ```

  and in the config object that carries its rules:

  ```js
  plugins: { "@typescript-eslint": tseslint.plugin },
  languageOptions: { parser: tseslint.parser },
  ```

  This registers the plugin and its parser and turns no rule on. A config that already spreads one
  of `tseslint.configs` has both registered.
- **Rules:** `@typescript-eslint/ban-ts-comment`.

### @eslint-community/eslint-plugin-eslint-comments

- **Registry:** npm, `@eslint-community/eslint-plugin-eslint-comments`.
- **Add it:** in the ESLint config:

  ```js
  import eslintComments from "@eslint-community/eslint-plugin-eslint-comments";
  ```

  and in the config object that carries its rules:

  ```js
  plugins: { "@eslint-community/eslint-comments": eslintComments },
  ```

- **Rules:** `@eslint-community/eslint-comments/require-description`.

### stylelint

- **Registry:** npm, `stylelint`.
- **Add it:** only where the project has `.css` files; a project styled with Tailwind alone has none
  to lint. Its `report*` settings go at the top level of `.stylelintrc.json`, beside its `rules`
  object. stylelint refuses a config with no `rules`, so a config without one adds it empty:

  ```json
  "rules": {}
  ```

- **Rules:** `reportDescriptionlessDisables`.

### eslint-plugin-dydo

- **Registry:** npm, published with every dydo release.
- **Add it:** in `package.json`'s `devDependencies`, where `<dydo version>` is the dydo release the
  project runs (`dydoVersion` in `dydo.json`):

  ```json
  "eslint-plugin-dydo": "<dydo version>"
  ```

  then in the ESLint config:

  ```js
  import dydo from "eslint-plugin-dydo";
  ```

  and `dydo.configs.recommended` in the exported config array.
- **Rules:** `dydo/comment-forms`, DR 074's comment forms. A comment is `TODO(remove-when: …)`,
  `QUIRK(<upstream>): …`, a tool directive, or a JSDoc comment on an exported declaration in a
  concrete target of the package's `exports` map, and holds no path, `file:line`, commit hash or
  time word. Every directive but a shebang, re-enables and opt-ins such as `eslint-enable` and
  `@ts-check` included, carries a reason on its own line after the directive, its arguments and
  ` -- `: at least one word with a letter. A comment its tool stops reading once a reason follows,
  such as `prettier-ignore` or a webpack magic comment, is not a directive and fails. A leading
  JSX pragma is a directive only where the rule's `jsxEmitter` option names TypeScript, which keeps
  it, and only where TypeScript applies it under the file's JSX runtime: `@jsx` and `@jsxFrag`
  need the classic runtime, set by `@jsxRuntime classic` in the file or the rule's `jsxRuntime`
  option, and `@jsxRuntime` takes only `classic` or `automatic`. Babel drops a reasoned pragma, and
  with nothing declared it fails. Setting either option, or widening the files it matches, loosens
  the lint and needs Balazs and a `dydo guard lift` the user runs (DR 075 §§9–10); for example, a
  project that compiles `.jsx` with `allowJs` and `jsx: "react"` declares
  `{ jsxEmitter: "typescript", jsxRuntime: "classic" }` for those files only under a lift. The
  package README lists the directives it recognises. dydo writes a rule only for a gap no maintained rule fills, and each is on at error
  in `dydo.configs.recommended`.

## Rules

Each entry says what its rule fails, where it fails a comment DR 074 allows, and which violations
it lets through. A rule fails nothing on the lines where a directive has turned it off. These rules
check one part of
[dydo DR 074](https://github.com/BalazsOrg/dydo/blob/8ee12c3ec54c06054d93e668261111eb0874743d/dydo/project/decisions/074-code-carries-no-prose.md):
that a tool directive carries a reason (§3). They read no other comment, and none judges whether
the text it counts is a reason. In JavaScript and TypeScript, `eslint-plugin-dydo` enforces DR
074's comment forms, a directive's one-line reason included; what it does not fail, review checks
(DR 074 §9). In CSS, no rule recorded here reads a comment that is not a `stylelint-disable`
directive, and no stylelint rule reads a comment inside a value, an at-rule's parameters or a
selector.

### @eslint-community/eslint-comments/require-description: a reason on ESLint directives

- **Tool:** @eslint-community/eslint-plugin-eslint-comments.
- **Why:** a code comment may carry a tool directive only with a reason (DR 074 §3). This rule
  fails each of these directive comments written with no `-- reason`:

  - on its own line at the top of a file: `/* eslint-disable */`,
    `/* eslint-disable no-console */`, `// eslint-disable-next-line no-console`,
    `/* eslint-disable-next-line no-console */`, the inline config `/* eslint no-console: "off" */`,
    `/* eslint-env node */`, `/* global foo */`, `/* globals foo */` and `/* exported a */`;
  - on its own line after code: `/* eslint-enable */` and `/* eslint-enable no-console */`;
  - at the end of a line of code: `// eslint-disable-line no-console` and
    `/* eslint-disable-line no-console */`.

  It also fails `/* eslint-disable no-console -- */` at the top of a file, where nothing follows the
  `--`. Other placements and forms are not guaranteed here; `eslint-plugin-dydo` fails any of them
  that carries no one-line reason.

- **Turn it on:**

  ```js
  "@eslint-community/eslint-comments/require-description": "error",
  ```

- **Notes:** the reason follows two hyphens:
  `// eslint-disable-next-line no-await-in-loop -- each step needs the one before`. In a `/* */`
  comment the rule accepts a reason over several lines; DYD-2458 keeps a reason to one line, which
  `eslint-plugin-dydo` enforces. ESLint 10 itself reports
  `/* eslint-env node -- the script runs in node */` as an error, reason and all.
  `// eslint-disable-next-line no-console --  -- the vendor shim needs it` fails though it carries
  a reason: a false rejection. `// eslint-disable-next-line no-console -- .` passes: a missed
  violation, which `eslint-plugin-dydo` fails.

### @typescript-eslint/ban-ts-comment: a reason on TypeScript directives

- **Tool:** typescript-eslint.
- **Why:** the same directive rule for the TypeScript compiler's directives (DR 074 §3). With the
  line below, the rule fails these directives, written in lowercase, when fewer than three
  characters follow the directive on its line, whitespace at either end not counted:

  - `// @ts-check`;
  - `@ts-expect-error` or `@ts-ignore` at the start of a `//` comment, or of a `/* */` comment's last
    line;
  - `// @ts-nocheck` before the file's first statement.

- **Turn it on:**

  ```js
  "@typescript-eslint/ban-ts-comment": ["error", { "ts-expect-error": "allow-with-description", "ts-ignore": "allow-with-description", "ts-nocheck": "allow-with-description", "ts-check": "allow-with-description" }],
  ```

- **Notes:** every directive is set, because the rule's own default lets a bare `@ts-check`
  through and bans `@ts-ignore` and `@ts-nocheck` even with a reason. The minimum of three
  characters is the rule's default, and every character counts, a colon or hyphens included, so
  `// @ts-ignore:` and `// @ts-expect-error --` fail. The rule counts the characters and does not
  read them, so three that give no reason pass: `// @ts-expect-error ---` is a missed violation,
  which `eslint-plugin-dydo` fails. DYD-2458 puts the reason after ` -- `, so
  `// @ts-expect-error -- IE` passes both rules and `// @ts-expect-error IE` fails both. The
  description follows the directive on its line:
  `// @ts-check -- the JavaScript here is typed through JSDoc`. TypeScript still reads each
  directive with a description. The rule reads only the directive's line, so a `/* */` comment
  whose reason sits only on the lines above the directive fails it. A `/* */` comment over several
  lines with the directive and a reason on its last line passes the rule, and `eslint-plugin-dydo`
  fails it: DYD-2458 keeps the directive and its reason on one line:

  ```ts
  // @ts-expect-error -- the vendor typings omit this field
  ```

### reportDescriptionlessDisables: a reason on stylelint disables

- **Tool:** stylelint.
- **Why:** a code comment may carry a tool directive only with a reason (DR 074 §3). This setting
  fails `/* stylelint-disable */`, `/* stylelint-disable color-named */`,
  `/* stylelint-disable-line color-named */` and `/* stylelint-disable-next-line color-named */`
  written with no `-- reason`, or with nothing after the `--`, when the comment stands on its own
  line: at the top of a file, between two rules, before an at-rule, first in a rule's block or
  between two declarations. Other placements and forms are not guaranteed.
- **Turn it on:** at the top level of `.stylelintrc.json`, beside `rules`:

  ```json
  "reportDescriptionlessDisables": true
  ```

- **Notes:** the reason follows two hyphens, with a space on both sides:
  `/* stylelint-disable-next-line color-named -- the brand colour is named */`. stylelint accepts
  a reason over several lines; DYD-2458 keeps a reason to one line, and no rule recorded here
  checks that. `/* stylelint-disable-next-line color-named --- */` passes, and so does
  `/* stylelint-enable */` with no reason, though DYD-2458 requires one on every directive: both
  are missed violations, which no rule recorded here fails.

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
