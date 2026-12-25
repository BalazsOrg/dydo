---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4428 - /verify-dydo leaves your home alone

## Summary

On Linux, the first step of `/verify-dydo` ran `dydo init` in your own home, and so added dydo's shell completions
to your `.bashrc` or `.zshrc`, or made a `.bash_profile` that hid your `.profile`. The skill's page said it changed
nothing. Every program its driver, `control_dydo.py`, starts now gets a throwaway home inside the run's scratch
folder, which `cleanup` deletes. Only NuGet's package folder is still shared, so a launch downloads no package you have.
The programs also get only the variables they need. Git alone, where it reads which candidate is tested, still runs
with your own settings.

If you ran the driver on Linux or macOS before, look in those files for the line `# dydo shell completions` and the
`eval` line below it. Remove both if you did not want them, and a `.bash_profile` that holds nothing else.

The driver's `archive` journey now works whatever your own Git settings say. It used to fail unless they named
`primary` as the default branch (DYD-4469).

On Windows and macOS this is not yet proved.

## Files Changed

- `skills/engineering/verify-dydo/scripts/control_dydo.py`
- `skills/engineering/verify-dydo/SKILL.md`
- `DynaDocs.Tests/coverage/tests/test_verify_dydo_driver.py`
