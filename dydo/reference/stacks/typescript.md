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

### dydo-check-test-placement

- **Registry:** a dydo release on GitHub. It is a command in [eslint-plugin-dydo](#eslint-plugin-dydo).
- **Add it:** with that package. The command runs independently of ESLint configuration.
- **Rules:** `frontend-test-placement`.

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

### dydo-check-structure

- **Registry.** A dydo release on GitHub. It is a command in [eslint-plugin-dydo](#eslint-plugin-dydo).
- **Add it.** With that package. The command runs independently of ESLint. Directory scans
  also need Git on `PATH`.
- **Rules.** `folder-size` and `catch-all` in `frontend` mode.

### stylelint

- **Registry:** npm, `stylelint`.
- **Add it:** only where the project has `.css` files; a project styled with Tailwind alone has none
  to lint. Its `report*` settings go at the top level of `.stylelintrc.json`, beside its `rules`
  object. stylelint refuses a config with no `rules`, so a config without one adds it empty:

  ```json
  "rules": {}
  ```

- **Rules:** `reportDescriptionlessDisables`.

### steiger

- **Registry.** npm, `steiger` and `@feature-sliced/steiger-plugin`.
- **Add it.** Choose compatible versions of the two packages for your project. Add these lines
  to `devDependencies` in the frontend's `package.json`, replacing each `<version>` separately.

  ```json
  "steiger": "<version>",
  "@feature-sliced/steiger-plugin": "<version>"
  ```

- **Rules.** The Feature-Sliced Design plugin provides the 18 `fsd/` rules listed below.

### eslint-plugin-dydo

- **Registry:** a dydo release on GitHub: a file on each one, from 4.0.0 on. The package requires
  Node.js 18.18.0 or later and declares ESLint 9 or later as a peer.
- **Add it:** in `package.json`'s `devDependencies`, where `<dydo version>`, both times, is the
  dydo release the project runs (`dydoVersion` in `dydo.json`):

  ```json
  "eslint-plugin-dydo": "https://github.com/BalazsOrg/dydo/releases/download/v<dydo version>/eslint-plugin-dydo-<dydo version>.tgz"
  ```

  then in the ESLint config:

  ```js
  import dydo from "eslint-plugin-dydo";
  ```

  and `dydo.configs.recommended` in the exported config array.
- **Rules:** `dydo/stepdown` and `dydo/comment-forms`, both at error.

  `dydo/comment-forms` checks DR 074's comment forms. A comment is `TODO(remove-when: …)`,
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
  package README lists the directives it recognises.

### eslint-plugin-perfectionist

- **Registry** npm.
- **Add it** as `"eslint-plugin-perfectionist": "<version>"` in `devDependencies`. The project
  chooses compatible versions of ESLint, TypeScript, `@typescript-eslint/parser` and
  Perfectionist, and supplies the class order below.
- **Rules** `perfectionist/sort-classes`.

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

### fsd/public-api and related rules: Feature-Sliced Design boundaries

- **Tool.** Steiger with `@feature-sliced/steiger-plugin`.
- **Why.** In `features/checkout/ui/`, the layer is `features`, the slice is `checkout` and
  the segment is `ui`. A page that imports `checkout/ui/Button` directly can break when the
  button moves. Importing through the slice's public API lets the slice change its layout
  without breaking the page.

  Choose the checks that fit your project. The names in this table share the `fsd/` prefix.

  | Rules | Why choose them |
  | --- | --- |
  | `public-api`, `no-public-api-sidestep` | Missing entry points and imports that bypass them expose a slice's internals. |
  | `no-layer-public-api`, `no-wildcard-exports` | A layer-wide entry point hides slice ownership. Wildcard exports can expose new names by accident. |
  | `segments-by-purpose`, `shared-lib-grouping` | Name segments by purpose and group a growing `shared/lib/` into smaller libraries so callers can find related code. |
  | `no-segmentless-slices`, `no-segments-on-sliced-layers` | Missing segments or segments directly under a sliced layer obscure which slice owns the code. |
  | `insignificant-slice`, `excessive-slicing` | A slice with few consumers or a layer with too many slices can signal that one concept has split across folders. |
  | `no-ui-in-app`, `no-processes` | An `app/ui/` segment or the obsolete `processes/` layer gives feature code a second home. |
  | `typo-in-layer-name`, `no-reserved-folder-names` | Misspelled layers and reserved names in the wrong place make the folder hierarchy hard to interpret. |
  | `inconsistent-naming`, `repetitive-naming`, `ambiguous-slice-names` | Inconsistent, repeated or ambiguous names make similar paths hard to tell apart. |
  | `import-locality` | Relative paths across slices tie callers to folder depth. Use relative imports within a slice and an alias across slices or layers. |

- **Turn it on.** In your frontend's `steiger.config.ts`, register the plugin and include
  only the rule lines you choose. This example shows the full selection.

  ```ts
  import fsd from '@feature-sliced/steiger-plugin';
  import { defineConfig, type Plugin } from 'steiger';

  export default defineConfig([
    fsd.plugin as Plugin,
    {
      rules: {
        'fsd/public-api': 'error',
        'fsd/no-public-api-sidestep': 'error',
        'fsd/segments-by-purpose': 'error',
        'fsd/shared-lib-grouping': 'error',
        'fsd/insignificant-slice': 'error',
        'fsd/no-ui-in-app': 'error',
        'fsd/typo-in-layer-name': 'error',
        'fsd/no-reserved-folder-names': 'error',
        'fsd/no-segmentless-slices': 'error',
        'fsd/no-segments-on-sliced-layers': 'error',
        'fsd/no-layer-public-api': 'error',
        'fsd/excessive-slicing': 'error',
        'fsd/inconsistent-naming': 'error',
        'fsd/repetitive-naming': 'error',
        'fsd/ambiguous-slice-names': 'error',
        'fsd/no-processes': 'error',
        'fsd/no-wildcard-exports': 'error',
        'fsd/import-locality': 'error',
      },
    },
  ]);
  ```

  For a frontend with its source in `src/`, run `steiger ./src --fail-on-warnings` as a
  package script from the frontend directory. Fix every finding and get a passing run in the
  same change that enables the rules.

- **Notes.** The plugin checks the layers it recognizes. A clean run says nothing about code
  outside those layers. `fsd/import-locality` checks how you write an import. It does not decide which
  slices or layers may depend on one another. The LC project uses ESLint zones and an
  architecture checker to enforce layer direction and restrict imports between peer slices.
  The selection above omits `fsd/forbidden-imports`, `fsd/no-cross-imports` and
  `fsd/no-higher-level-imports`. Check separately how your project enforces those boundaries.

### dydo-check-structure: frontend folder size and catch-all names

- **Tool.** `dydo-check-structure frontend` from the locally installed `eslint-plugin-dydo`.
- **Why.** A folder with more than 15 direct source files or a catch-all name makes it hard
  to find the code for one concept. Split it by concept. Subfolders have their own counts.

  The cap counts direct `.ts`, `.tsx`, `.mts`, `.mjs` and `.css` files, including `index.ts`.
  It excludes filenames containing `.test.` or `.spec.`. The checker skips `__tests__/` and
  `__mocks__/` at any depth and `generated/` directly under the source root.

  It flags `services`, `helpers`, `utils`, `common`, `misc`, `util`, `components`, `hooks`, `types`,
  `primitives`, `sections` and `constants`, plus `shared` below the first level. For example,
  `shared/` at the source root passes and `features/player/shared/` fails.
  The checker matches whole folder names case-insensitively, including ancestor names.

- **Turn it on.** Choose each source root and check its full Git inventory, including
  unchanged files. For a root at `src/frontend/`, add this line to `scripts` in the project's
  `package.json` and run `npm run check:structure:frontend`. Fix all findings in the same change.

  ```json
  "check:structure:frontend": "dydo-check-structure frontend src/frontend --source-root src/frontend"
  ```

- **Notes.** The directory selects Git-tracked paths. Untracked files do not count. The source
  root defaults to the Git worktree root. Keep `--source-root` fixed when selecting a subtree
  so the checker still sees the selected folder and its ancestors below that root.
  For standard input, use `dydo-check-structure frontend -` with a complete, nonempty
  `git ls-files -z` inventory relative to the source root. Exit 0 means no findings, 1 reports
  offending paths, and 2 signals a usage or input error, including an empty inventory.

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

### frontend-test-placement: keep frontend tests in their concept folder's `__tests__/`

- **Tool:** `dydo-check-test-placement`.
- **Why:** the [frontend placement rule](https://linear.app/bodnar-balazs/issue/DYD-1611/frontend-tests-live-in-their-concept-folders-tests)
  puts every test in the `__tests__/` directory of the concept it exercises, even when it has
  no matching source file. Keep its filename so [agents can find it by name](https://linear.app/bodnar-balazs/issue/LC-1942/frontend-folder-structure-regroup-by-concept-all-the-way-down-tests).
- **Turn it on:** scan above concept folders. Cover every directory the runners search, such as
  `src/`, `fixtures/` and `e2e/`. Starting at or inside `__tests__/` can flag correctly placed
  tests because the checker recognises only child directories.

  With the package installed, run it once per scan root from a
  `package.json` script so the local command is on `PATH`. Replace `<scan-root>` with an absolute
  path or a path relative to the package directory.

  ```sh
  dydo-check-test-placement "<scan-root>"
  ```

  In a dydo source checkout, run once per scan root from the repository root. Relative paths
  start there.

  ```sh
  node tools/frontend-test-placement/check.mjs "<scan-root>"
  ```

- **Notes:** the recursive scan includes files runners miss. It skips symlink entries and
  directories named exactly `__tests__`. It reports regular files with `.test.` or `.spec.` in
  their names. It exits 0 silently on a clean scan, 1 for misplaced files and 2 for the wrong
  argument count. A missing or unreadable root can also cause exit 1 with a filesystem error.
  Review concept ownership and look for tests with other filenames.

### dydo/stepdown: put callers before helpers

- **Tool** eslint-plugin-dydo.
- **Why** Modules read top down, with callers above shared helpers and recursive groups together.
- **Turn it on** with `dydo.configs.recommended`. Stepdown works without Perfectionist.
- **Notes** If moving a binding risks an early read, ESLint reports the risk without a fix.

### perfectionist/sort-classes: group class members

- **Tool** eslint-plugin-perfectionist with dydo's guard.
- **Why** Members are easy to find by group without sorting by name.
- **Turn it on** with `guardClassOrder`, which eslint-plugin-dydo exports.
  In `eslint.config.mjs`, use the dydo import and recommended config once. Replace any
  Perfectionist registration for these files (even from a preset) with the guarded one.

```js
import dydo, { guardClassOrder } from "eslint-plugin-dydo";
import perfectionist from "eslint-plugin-perfectionist";
import parser from "@typescript-eslint/parser";

const sortClasses = perfectionist.rules?.["sort-classes"];
if (!sortClasses) throw new Error("Missing perfectionist/sort-classes");

const guarded = {
  ...perfectionist,
  rules: {
    ...perfectionist.rules,
    "sort-classes": guardClassOrder(sortClasses),
  },
};

export default [
  dydo.configs.recommended,
  {
    files: ["**/*.{ts,tsx}"],
    languageOptions: { parser },
    plugins: { perfectionist: guarded },
    rules: {
      "perfectionist/sort-classes": ["error", {
        type: "unsorted",
        useExperimentalDependencyDetection: true,
        newlinesBetweenOverloadSignatures: "ignore",
        groups: [
          "index-signature",
          ["static-property", "static-accessor-property", "static-block"],
          ["property", "accessor-property"],
          "constructor", "static-method", ["get-method", "set-method"],
          "public-method", "protected-method", "private-method",
        ],
      }],
    },
  },
];
```

The guard withholds the whole class fix if it cannot preserve the order of static initializers,
instance initializers, constructor keys and prototype keys. Errors remain.

Check with `npx eslint .` and apply fixes with `npx eslint . --fix`. Resolve remaining errors
in the same change.

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
