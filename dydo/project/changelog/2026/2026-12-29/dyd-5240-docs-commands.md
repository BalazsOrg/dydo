---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5240 - Docs commands keep authored pages and use the project's docs

## Summary

In 4.0.0, running from a component folder uses the same documentation as running at the project root.
Fix leaves excluded pages, linked folders and project configuration alone. It lists incoming links before
refusing a rename. Index keeps authored pages and omits links to absent pages. Graph prefers a local file
over its namesake at the docs root. Check accepts relative links to existing evidence files of any extension.

## Files Changed

- Docs discovery, scanning and index generation in `Services/`
- Fix, index, graph and exclusion diagnostics in `Commands/` and link validation in `Rules/`
- Command tests in `DynaDocs.Tests/Docs/` and the [command reference](../../../../reference/dydo-commands-core.md)
