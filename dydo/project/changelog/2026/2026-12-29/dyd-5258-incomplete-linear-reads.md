---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5258 - Retry incomplete Linear reads

## Summary

In 4.0.0, survey, board and map restart a read once when Linear repeats a ticket across pages or omits a started ticket from a history lookup. A second inconsistent read reports an error. This prevents a plausible count from hiding missing work and a missing history result from raising a false quiet alert.

## Files Changed

- The Linear reader in `Services/Map/`, fake Linear and survey command tests
- The Linear command reference and its scaffold copy
