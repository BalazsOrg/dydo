---
area: project
type: changelog
date: 2026-12-28
---

# DYD-5123 - The ESLint plugin's example checks TypeScript files

## Summary

A TypeScript project that copied the config from the README of `eslint-plugin-dydo`, or followed the entry for `dydo/stepdown` on the
TypeScript page, had no file checked and heard nothing about it. ESLint reads a TypeScript file only when the config names it.

The plugin has a second config, `dydo.configs.typescript`, which names `.ts`, `.tsx`, `.mts` and `.cts` files. The README and the page
now show a whole config with it and with the parser, and say how to find out whether ESLint reads a file.
`dydo.configs.recommended` is unchanged.

## Upgrade steps

None is needed. A project that copied the short example should take the new one. It may then see findings for the first time.

## Files Changed

- `lint/eslint-plugin-dydo/plugin.mjs`, `index.d.mts` and `README.md`
- `lint/eslint-plugin-dydo/test/documented-config.test.mjs` (new) and `types.test.mjs`
- `lint/check-typed-consumer.mjs`
- `dydo/reference/stacks/typescript.md` and its copy in `Scaffold/`
