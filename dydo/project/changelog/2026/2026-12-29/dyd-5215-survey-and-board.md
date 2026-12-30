---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5215 - Survey and board show who holds the work and what needs attention

## Summary

- In 4.0.0, captains record their T3 link when starting work. A handover mentioning two threads cannot replace the holder. Recovery instructions point to the section a captain can read.
- Survey leaves AFK Questions without a priority and keeps FutureFeature out of the work queues until the user promotes it.
- Board and map recognise verdicts set as code and round headings. Reviewers have a line to use for FAIL.
- Titled holder comments work with or without the angle brackets Linear adds around the address.
- At every depth, closing a Review or the last ordinary child starts a fresh two hours before a quiet alert.

## Files Changed

- `Services/Survey/`, `Services/Map/` and their fake Linear command tests in `DynaDocs.Tests/`
- The ticket-captain and wayfinder skills, the Linear command reference and workspace standard, including the scaffold copies
- Survey reserves the Project's Inquisition for commissioning even under a landing. It gives one warning when more than twelve open tickets stand at the top of the Project.
