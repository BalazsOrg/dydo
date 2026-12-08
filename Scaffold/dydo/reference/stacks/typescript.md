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

  and `...tseslint.configs.recommended` in the exported config array, which registers the
  `@typescript-eslint` plugin.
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
  to lint. Its rules go in the `rules` object of `.stylelintrc.json`.
- **Rules:** `comment-pattern`, `comment-word-disallowed-list`.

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

### @typescript-eslint/ban-ts-comment: a reason on every `@ts-expect-error`

- **Tool:** typescript-eslint.
- **Why:** the same directive rule for the TypeScript compiler's directives (DR 074):
  `@ts-expect-error` only with a description, `@ts-ignore` and `@ts-nocheck` not at all.
- **Turn it on:**

  ```js
  "@typescript-eslint/ban-ts-comment": ["error", { "ts-expect-error": "allow-with-description" }],
  ```

- **Notes:** the options left out keep their defaults: `ts-ignore` and `ts-nocheck` are reported
  wherever they appear, and a description is at least 3 characters (`minimumDescriptionLength`).

### comment-pattern: a CSS comment takes an allowed form

- **Tool:** stylelint.
- **Why:** DR 074 allows a comment only in a fixed form. In CSS that is `TODO(remove-when: …)`,
  `QUIRK(<upstream>): …` or a stylelint directive with a reason; any other comment fails. stylelint
  covers CSS, so dydo writes no CSS rule of its own.
- **Turn it on:**

  ```json
  "comment-pattern": "^(TODO\\(remove-when: .+\\)|QUIRK\\([^)]+\\): .+|stylelint-(disable|disable-line|disable-next-line)( .+)? -- .+|stylelint-enable( .+)?)$"
  ```

- **Notes:** the pattern is tested against each comment's text between `/*` and `*/`, stylelint's
  own directives included, so a `stylelint-disable` without ` -- <reason>` fails it. `.` matches no
  line break, so every allowed comment is one line.

### comment-word-disallowed-list: no time words in a CSS comment

- **Tool:** stylelint.
- **Why:** DR 074 §7 bans time words in every comment, an allowed form included: a time word is a
  trap.
- **Turn it on:**

  ```json
  "comment-word-disallowed-list": ["/\\b(new|old|now|currently)\\b/i", "/in a real implementation/i"]
  ```

- **Notes:** stylelint does not check comments inside selector and value lists.

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
- [Coding Standards](../../guides/coding-standards.md) - the project's coding rules
