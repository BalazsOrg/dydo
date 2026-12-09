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
- **Rules:** `reportDescriptionlessDisables`, `comment-pattern`, `comment-word-disallowed-list`,
  `selector-disallowed-list`.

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

### @eslint-community/eslint-comments/require-description: a reason on every ESLint directive

- **Tool:** @eslint-community/eslint-plugin-eslint-comments.
- **Why:** a code comment may carry a tool directive only with a reason
  ([dydo DR 074](https://github.com/BalazsOrg/dydo/blob/8ee12c3ec54c06054d93e668261111eb0874743d/dydo/project/decisions/074-code-carries-no-prose.md)
  §3). This rule fails an ESLint directive comment, `eslint-disable` and its line forms included,
  that gives none.
- **Turn it on:**

  ```js
  "@eslint-community/eslint-comments/require-description": "error",
  ```

- **Notes:** the reason follows two hyphens:
  `// eslint-disable-next-line no-await-in-loop -- each step needs the one before`.

  A described disable of this rule turns it off for the lines it covers, so a directive there
  passes without a reason: after
  `/* eslint-disable @eslint-community/eslint-comments/require-description -- … */`, a bare
  `/* eslint-disable @typescript-eslint/ban-ts-comment */` passes, and a bare `// @ts-check` under
  it too. `no-restricted-disable` from the same plugin would also fail the described disable, which
  DR 074 allows. dydo owns this gap, under dydo's DYD-1609; until a rule closes it, review is its
  only check (DR 074 §9).

### @typescript-eslint/ban-ts-comment: a reason on every TypeScript directive

- **Tool:** typescript-eslint.
- **Why:** the same directive rule for the TypeScript compiler's directives (DR 074):
  `@ts-expect-error` and `@ts-check` only with a description, `@ts-ignore` and `@ts-nocheck` not
  at all.
- **Turn it on:**

  ```js
  "@typescript-eslint/ban-ts-comment": ["error", { "ts-expect-error": "allow-with-description", "ts-ignore": true, "ts-nocheck": true, "ts-check": "allow-with-description" }],
  ```

- **Notes:** every directive is set, because the rule's own default lets a bare `@ts-check`
  through. The description follows the directive on its line, at least 3 characters
  (`minimumDescriptionLength`): `// @ts-check -- the JavaScript here is typed through JSDoc`.
  TypeScript still reads a described `@ts-check`.

  The rule reads a directive only in lowercase, while TypeScript reads `@ts-check` and
  `@ts-nocheck` in any case: `// @TS-CHECK` and `// @Ts-NoCheck` pass the rule and still turn
  checking on or off. ESLint's `no-warning-comments` matches its terms in any case, so it would
  also fail the described lowercase directive. dydo owns this gap, under dydo's DYD-1609; until a
  rule closes it, review is its only check.

### reportDescriptionlessDisables: a reason on every stylelint disable

- **Tool:** stylelint.
- **Why:** a code comment may carry a tool directive only with a reason (DR 074 §3). A bare
  `/* stylelint-disable */` turns `comment-pattern` off for every comment after it, the disable
  itself included, so `comment-pattern` cannot fail it. This setting fails every
  `stylelint-disable`, `-disable-line` and `-disable-next-line` that gives no reason.
- **Turn it on:** at the top level of `.stylelintrc.json`, beside `rules`:

  ```json
  "reportDescriptionlessDisables": true
  ```

- **Notes:** the reason follows two hyphens, with a space on both sides:
  `/* stylelint-disable-next-line color-named -- the brand colour is named */`. A
  `stylelint-enable` is not a disable; `comment-pattern` fails one without a reason, except where
  a described disable has turned `comment-pattern` off: `/* stylelint-enable comment-pattern */`
  closing such a range passes.

### comment-pattern: a CSS comment takes an allowed form

- **Tool:** stylelint.
- **Why:** DR 074 allows a comment only in a fixed form. In CSS that is `TODO(remove-when: …)`,
  `QUIRK(<upstream>): …` or a stylelint directive with a reason; any other comment fails.
- **Turn it on:**

  ```json
  "comment-pattern": "^(TODO\\(remove-when: .+\\)|QUIRK\\([^)]+\\): .+|stylelint-(disable|disable-line|disable-next-line|enable)( .+)? -- .+)$"
  ```

- **Notes:** the pattern is tested against each comment's text between `/*` and `*/`, stylelint's
  own directives included, so a `stylelint-enable` without ` -- <reason>` fails it, but for the
  one case listed below. `.` matches no line break, so every allowed comment is one line.

  What the CSS rules reach: `comment-pattern` and `comment-word-disallowed-list` read every comment
  that stands on its own between rules, declarations and at-rules, and `selector-disallowed-list`
  fails a comment inside a selector. These pass whatever they say:

  - a comment before a selector's `{`: `a /* … */ {`
  - a comment between a property and its colon: `color /* … */: red`
  - a comment inside a declaration value: `color: /* … */ red`, `color: red /* … */;`
  - a comment inside or after an at-rule's parameters: `@media /* … */ screen`,
    `@media screen /* … */ {`
  - a `stylelint-enable comment-pattern` without a reason, inside a described disable of
    `comment-pattern` (reportDescriptionlessDisables, above)
  - the file references `comment-word-disallowed-list` lets through (its Notes, below)

  No stylelint rule reads those. dydo owns the gap (DR 074 §11); whether dydo's own lint takes CSS
  back is open, under dydo's Question DYD-2305. Until a rule closes it, review is its only check
  (DR 074 §9).

### comment-word-disallowed-list: no time words or file references in a CSS comment

- **Tool:** stylelint.
- **Why:** DR 074 §7 bans time words, paths, `file:line` and hashes in every comment, an allowed
  form included: a time word and a file reference are traps. Ticket IDs, DR IDs and URLs stay
  allowed inside an allowed form.
- **Turn it on:**

  ```json
  "comment-word-disallowed-list": [
    "/(?<!:\\/\\/\\S*)\\b(new|old|now|currently)\\b/i",
    "/in a real implementation/i",
    "/(?<!:\\/\\/\\S*)(?<![\\w:/.-])(\\.{0,2}\\/[\\w.-]|[\\w.-]+\\/[\\w.-]+\\/|[\\w.-]*\\/[\\w./-]*\\.[A-Za-z])/",
    "/(?<!:\\/\\/\\S*)(?<![\\w\\\\.-])([A-Za-z]:[\\\\/][\\w.-]|[\\w.-]+\\\\[\\w.-]*\\.[A-Za-z])/",
    "/(?<!:\\/\\/\\S*)(?<![\\w:/.-])[\\w-]+(\\.[\\w-]+)*\\.[A-Za-z]\\w*:\\d/",
    "/(?<!:\\/\\/\\S*)(?<![\\w/#.:-])(?=[0-9a-f]*[a-f])(?=[0-9a-f]*\\d)[0-9a-f]{7,40}(?![\\w-])/"
  ]
  ```

- **Notes:** every pattern but the second skips the rest of a word after `://`, so a URL passes
  whole, its path, query, port and commit hash included. A URL here is a word with `://` in it;
  `example.com:8080` without its scheme reads as `file:line` and fails. The third pattern fails a
  path: a word that starts with `/`, `./` or `../`, holds two slashes, or holds a slash and ends in
  a file extension (`lint/check.sh`). The fourth fails a Windows path: a drive (`C:\src`,
  `C:/src`) or a backslash before a name with an extension (`src\theme.css`). The fifth fails
  `file:line` (`theme.css:12`); the sixth, a lowercase hex hash of 7 to 40 characters with a
  letter and a digit in it (`f420e233b`). They let through a file name with no line (`theme.css`),
  a path with one separator and no extension (`src/theme`, which reads like `and/or`), a line after
  a file name with no extension (`Makefile:31`, which reads like `node:20`), and an uppercase hash.
  Those are part of the gap comment-pattern's Notes name.

### selector-disallowed-list: no comment inside a selector

- **Tool:** stylelint.
- **Why:** `comment-pattern` does not read a comment inside a selector (`a /* … */, b`), so prose
  there would pass it. This fails any such comment; an allowed comment stands on its own, between
  rules.
- **Turn it on:**

  ```json
  "selector-disallowed-list": ["/^([^\"'\\\\/]|\\\\.|\\/(?!\\*)|\"(\\\\.|[^\"\\\\])*\"|'(\\\\.|[^'\\\\])*')*\\/\\*/"]
  ```

- **Notes:** in a project that already sets `selector-disallowed-list`, the pattern joins its
  array. It skips quoted strings, so `input[accept="image/*"]` passes. A comment just before the
  selector's `{` is not part of the selector and passes (comment-pattern's Notes).

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
- [Coding Standards](../../guides/coding-standards.md) - the project's coding rules
