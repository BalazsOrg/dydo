---
area: project
type: changelog
date: 2026-12-17
---

# DYD-3284 - CI runs the Node test stack

## Summary

Hosted CI now runs the Node test stack on every pull request and on every push to `master`,
`main` and `feature/**` ([DYD-3284](https://linear.app/bodnar-balazs/issue/DYD-3284)).

- A new `node-tests` job in `.github/workflows/ci.yml` installs the locked coverage dependencies
  and runs `node DynaDocs.Tests/coverage/node_tests.cjs`. Until now no workflow ran it, so the
  eslint-plugin-dydo class-order, plugin and package tests never ran in CI.
- The runner now also searches `lint/structure` and `tools/frontend-test-placement/__tests__`.
  The structure and test-placement tests sat outside its folders, so even a local run skipped them.
- A new test fails when any tracked `*.test.js`, `*.test.cjs` or `*.test.mjs` file falls outside
  the runner's folders.

The strict typed-consumer check ([DYD-3243](https://linear.app/bodnar-balazs/issue/DYD-3243)) is not
part of this job. It needs a clean consumer with the packed plugin, TypeScript and `@types/node`.
The coverage lockfile pins no `@types/node`, so the check would need a new locked consumer.
