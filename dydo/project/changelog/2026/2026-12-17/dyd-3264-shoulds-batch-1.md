---
area: project
type: changelog
date: 2026-12-17
---

# DYD-3264 - A jump to a hidden card shows it, and two stale c8 comments go

## Summary

Two review shoulds from 16 December, fixed in one batch
([DYD-3264](https://linear.app/bodnar-balazs/issue/DYD-3264)).

- `dydo map`: a visit whose focus sits inside collapsed cards, such as a jump to a nested external
  blocker, now opens those cards once its map arrives, adds them to the URL as `expanded`
  parameters and centres the focused card. Before, the URL named the focus but the card stayed
  hidden in a fitted map ([DYD-3257](https://linear.app/bodnar-balazs/issue/DYD-3257)). Ordinary
  Project switches still open collapsed, and a later collapse still hides the card.
- The c8 coverage tool loses two comments that no longer matched the code: the "Under c8" note on
  the suite wrapper, and the dump-wait note in its campaign test
  ([DYD-3260](https://linear.app/bodnar-balazs/issue/DYD-3260)). Behaviour is unchanged.
