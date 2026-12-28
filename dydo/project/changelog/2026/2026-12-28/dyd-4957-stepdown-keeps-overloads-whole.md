---
area: project
type: changelog
date: 2026-12-28
---

# DYD-4957 - The function order fix keeps overloads and file directives in place

## Summary

`eslint --fix` with `dydo/stepdown` puts callers above the functions they call. In four cases it left something behind that
belongs to a function or to the whole file, and the next lint run was clean:

- `export default function` without a name moved away from its overload signatures, and TypeScript no longer compiled the file.
- `@overload` comments with a blank line between them stayed behind and then described the next function, which changed its public type.
- `@jest-environment`, `@vitest-environment` and `@flow` at the head of a file moved down with the first function.
- A pair of `node:coverage disable` and `node:coverage enable` changed places.

Signatures and `@overload` comments now travel with their function, and file directives stay at the top. Where a comment would still
end up with another function, or a file has `node:coverage` directives, the rule reports the order and changes nothing.

## Files Changed

- `lint/eslint-plugin-dydo/rules/stepdown.mjs` and `order-safety.mjs`, which `guardClassOrder` uses too
- `lint/eslint-plugin-dydo/test/stepdown-attachments.test.mjs` (new)
