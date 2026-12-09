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
  to lint. Its rules go in the `rules` object of `.stylelintrc.json`, its `report*` settings at the
  top level beside `rules`.
- **Rules:** `reportDescriptionlessDisables`, `comment-pattern`, `comment-word-disallowed-list`.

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
- **Rules:** none yet. dydo writes a rule only for a gap no maintained rule fills, and each is on at
  error in `dydo.configs.recommended`.

## Rules

Each entry says what its rule fails, and where it fails a comment DR 074 allows. A rule fails
nothing on the lines where a directive has turned it off. These third-party rules approximate
[dydo DR 074](https://github.com/BalazsOrg/dydo/blob/8ee12c3ec54c06054d93e668261111eb0874743d/dydo/project/decisions/074-code-carries-no-prose.md)
only in part. They leave these gaps, each closed by dydo's own lint; until that lint fails a gap,
review is its check (DR 074 §9):

- **JavaScript and TypeScript:** every comment that is not a directive, so prose, a `TODO` or
  `QUIRK` out of form, and time words, paths, `file:line` and hashes in any comment; and a
  TypeScript directive whose description is hyphens alone (`// @ts-expect-error --`).
  `eslint-plugin-dydo` closes them (dydo's DYD-1609).
- **CSS:** a comment that does not stand on its own, inside a selector, a declaration or an
  at-rule's parameters, which neither comment-pattern nor comment-word-disallowed-list reads; and
  paths, `file:line` and hashes in any comment. The lint dydo's Question DYD-2305 settles closes
  them.

### @eslint-community/eslint-comments/require-description: a reason on ESLint directives

- **Tool:** @eslint-community/eslint-plugin-eslint-comments.
- **Why:** a code comment may carry a tool directive only with a reason (DR 074 §3). This rule
  fails these directive comments when no reason follows two or more hyphens set off by whitespace:

  - a `/* */` comment that starts with `eslint` and a space (an inline config), `eslint-disable`,
    `eslint-enable`, `global`, `globals` or `exported`;
  - a `//` comment, or a `/* */` comment on one line, that starts with `eslint-disable-line`; ESLint
    itself reports a `/* */` one over several lines, which this rule skips;
  - a `//` or `/* */` comment that starts with `eslint-disable-next-line`.

- **Turn it on:**

  ```js
  "@eslint-community/eslint-comments/require-description": "error",
  ```

- **Notes:** the reason follows two hyphens:
  `// eslint-disable-next-line no-await-in-loop -- each step needs the one before`. In a `/* */`
  comment it may run over several lines. The rule ends the reason at the next run of two or more
  hyphens set off by whitespace. So when nothing but two or more whitespace characters stands
  between the first run and a second, as in `--  -- the vendor shim needs it`, it finds no reason
  and fails the comment, though ESLint reads one: a false rejection.

### @typescript-eslint/ban-ts-comment: a reason on TypeScript directives

- **Tool:** typescript-eslint.
- **Why:** the same directive rule for the TypeScript compiler's directives (DR 074 §3). With the
  line below, the rule fails these directives, written in lowercase, when only whitespace follows
  the directive on its line:

  - `// @ts-check`;
  - `@ts-expect-error` or `@ts-ignore` at the start of a `//` comment, or of a `/* */` comment's last
    line;
  - `// @ts-nocheck` before the file's first statement.

- **Turn it on:**

  ```js
  "@typescript-eslint/ban-ts-comment": ["error", { "minimumDescriptionLength": 1, "ts-expect-error": "allow-with-description", "ts-ignore": "allow-with-description", "ts-nocheck": "allow-with-description", "ts-check": "allow-with-description" }],
  ```

- **Notes:** every directive is set, because the rule's own default lets a bare `@ts-check`
  through and bans `@ts-ignore` and `@ts-nocheck` even with a reason. The minimum length is 1,
  because DR 074 sets none and the rule's default of 3 fails a short reason
  (`// @ts-expect-error IE`). The description follows the directive on its line:
  `// @ts-check -- the JavaScript here is typed through JSDoc`. TypeScript still reads each
  directive with a description. The rule reads no other line, so it fails a `/* */` comment whose
  reason sits only on the lines above the directive, though TypeScript reads the directive: a false
  rejection. A reason over several lines goes in a `/* */` comment with the directive on its last
  line and some of the reason after it, where the rule and TypeScript both read it:

  ```ts
  /* the vendor typings omit this field,
     see https://example.com/issues/12
     @ts-expect-error -- until the vendor ships them */
  ```

### reportDescriptionlessDisables: a reason on stylelint disables

- **Tool:** stylelint.
- **Why:** a code comment may carry a tool directive only with a reason (DR 074 §3). This setting
  fails a `stylelint-disable`, `stylelint-disable-line` or `stylelint-disable-next-line` comment,
  wherever it sits, with no reason after a `--`. comment-pattern needs it: a bare
  `/* stylelint-disable */` turns comment-pattern off for every comment after it, itself included.
- **Turn it on:** at the top level of `.stylelintrc.json`, beside `rules`:

  ```json
  "reportDescriptionlessDisables": true
  ```

- **Notes:** the reason follows two hyphens, with a space on both sides:
  `/* stylelint-disable-next-line color-named -- the brand colour is named */`. It may run over
  several lines.

### comment-pattern: a CSS comment takes an allowed form

- **Tool:** stylelint.
- **Why:** DR 074 allows a comment only in a fixed form (§3, §5). This rule reads each comment that
  stands on its own: at the top level of a file or block, before or after a rule or at-rule, before
  a declaration or after a declaration's `;`. It fails one whose text, between `/*` and `*/` and
  trimmed, is none of these:

  - `TODO(remove-when: …)` on one line, with a condition that is not blank;
  - `QUIRK(<upstream>): …` on one line, with an upstream that is not blank;
  - `stylelint-disable`, `stylelint-disable-line`, `stylelint-disable-next-line` or
    `stylelint-enable`, with or without rule names, then two or more hyphens set off by whitespace
    and a reason, on one line or several.

  So it fails a `stylelint-enable` with no reason.
- **Turn it on:**

  ```json
  "comment-pattern": "^(TODO\\(remove-when: .*\\S.*\\)|QUIRK\\(.*?\\S.*?\\): .+|stylelint-(disable|disable-line|disable-next-line|enable)(\\s[\\s\\S]*?)?\\s-{2,}\\s+\\S[\\s\\S]*)$"
  ```

- **Notes:** the text is trimmed first, so a form may sit on a line of its own between a `/*` line
  and a `*/` line.

### comment-word-disallowed-list: no time words in a CSS comment

- **Tool:** stylelint.
- **Why:** DR 074 §7 bans time words in every comment, an allowed form included: they are a trap.
  This rule reads the comments comment-pattern reads, but for a source-map comment (`/*# …`). It
  fails one that holds `new`, `old`, `now` or `currently`, in any letter case, as a word standing
  alone: a space or the comment's start or end on each side, apart from any `(`, `[`, `"` or `'`
  before it and any `)`, `]`, `"`, `'`, `.`, `,`, `;`, `!` or `?` after it.
- **Turn it on:**

  ```json
  "comment-word-disallowed-list": ["/(?<!\\S)[(\\[\"']*(new|old|now|currently)[)\\]\"'.,;!?]*(?!\\S)/i"]
  ```

- **Notes:** a URL holds no space, so a time word inside one (`https://example.com/new`,
  `mailto:new@example.com`) never stands alone, and the URL passes. The list holds the time words
  only; DR 074 §7's paths, `file:line` and hashes are left to dydo's own lint (above).

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
- [Coding Standards](../../guides/coding-standards.md) - the project's coding rules
