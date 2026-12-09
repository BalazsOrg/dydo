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
- **Rules:** none yet. dydo writes a rule only for a gap no maintained rule fills, and each is on at
  error in `dydo.configs.recommended`.

## Rules

Each entry says what its rule fails, where it fails a comment DR 074 allows, and which violations
it lets through. A rule fails nothing on the lines where a directive has turned it off. These rules
check one part of
[dydo DR 074](https://github.com/BalazsOrg/dydo/blob/8ee12c3ec54c06054d93e668261111eb0874743d/dydo/project/decisions/074-code-carries-no-prose.md):
that a tool directive carries a reason (§3). They read no other comment, and none judges whether
the text it counts is a reason. DR 074's comment forms are enforced by `eslint-plugin-dydo`
(DYD-1609); CSS comment forms are tracked in DYD-2305. Until a dydo rule fails a violation, review
is its check (DR 074 §9).

### @eslint-community/eslint-comments/require-description: a reason on ESLint directives

- **Tool:** @eslint-community/eslint-plugin-eslint-comments.
- **Why:** a code comment may carry a tool directive only with a reason (DR 074 §3). This rule
  fails these directive comments when no reason follows two or more hyphens set off by whitespace.
  It knows each by its first word, which ends at whitespace (a space, a tab or a newline) or at the
  comment's end, so `/* eslint */` alone fails:

  - a `/* */` comment whose first word is `eslint` (an inline config), `eslint-env`,
    `eslint-disable`, `eslint-enable`, `global`, `globals` or `exported`; ESLint 10 itself reports
    every such `eslint-env` comment, with a reason or without, as no longer supported;
  - a `//` comment, or a `/* */` comment on one line, whose first word is `eslint-disable-line`;
    ESLint itself reports a `/* */` one over several lines, which this rule skips;
  - a `//` or `/* */` comment whose first word is `eslint-disable-next-line`.

- **Turn it on:**

  ```js
  "@eslint-community/eslint-comments/require-description": "error",
  ```

- **Notes:** the reason follows two hyphens:
  `// eslint-disable-next-line no-await-in-loop -- each step needs the one before`. In a `/* */`
  comment it may run over several lines. The rule ends the reason at the next run of two or more
  hyphens set off by whitespace. So when nothing but two or more whitespace characters stands
  between the first run and a second, as in `--  -- the vendor shim needs it`, it finds no reason
  and fails the comment, though ESLint reads one: a false rejection. Any other text after the
  hyphens counts as a reason, so `// eslint-disable-next-line no-console -- .` passes: a missed
  violation, left to `eslint-plugin-dydo` (DYD-1609).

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
  `// @ts-ignore:` and `// @ts-expect-error --` fail. DR 074 sets no length for a reason (§5), so
  a reason of one or two characters straight after the directive fails though DR 074 allows it:
  `// @ts-expect-error IE` is a false rejection, and `// @ts-expect-error -- IE` passes. The rule
  counts the characters and does not read them, so three that give no reason pass:
  `// @ts-expect-error ---` is a missed violation, left to `eslint-plugin-dydo` (DYD-1609). The
  description follows the directive on its line:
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
  fails a comment whose first word is `stylelint-disable`, `stylelint-disable-line` or
  `stylelint-disable-next-line` and that holds no `--`, or nothing but whitespace after its first
  `--`. It reads such a comment where a rule, an at-rule or a declaration can stand; in a rule or
  an at-rule, anywhere before its `{` or `;`; and anywhere in a declaration, but for the
  `!important` positions in the notes.
- **Turn it on:** at the top level of `.stylelintrc.json`, beside `rules`:

  ```json
  "reportDescriptionlessDisables": true
  ```

- **Notes:** the reason follows two hyphens, with a space on both sides:
  `/* stylelint-disable-next-line color-named -- the brand colour is named */`. It may run over
  several lines. The setting counts any other text after the first `--` as the reason, so
  `/* stylelint-disable-next-line color-named --- */` passes; it reads no `stylelint-enable`, so
  `/* stylelint-enable */` passes with no reason; and it reads no comment after a `!important`
  written as one word, in any letter case, nor one between a `!` and its `important`, so
  `a { color: red !important /* stylelint-disable-next-line color-named */; }` passes. All three
  are missed violations, tracked in DYD-2305.

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
- [Coding Standards](../../guides/coding-standards.md) - the project's coding rules
