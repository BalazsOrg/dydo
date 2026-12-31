---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4469 - /verify-dydo's driver ends cleanly on Linux

## Summary

- **A terminated run stops.** On SIGTERM, which `timeout` sends, or SIGHUP, the driver left its child running and the
  run locked for good. Both now end a run as Ctrl-C does.
- **A dead driver blocks nothing on Linux and macOS.** The next command takes its run over, once no process of the dead
  driver runs in it.
- **A program that cannot start** is reported as such on Linux and macOS, and its run can be cleaned up. On Windows this
  and a dead driver still lock the run (DYD-4583).
- **Runs are private on Linux and macOS.** They now live in `dydo-verification-<uid>` under the temporary folder, closed
  to other users. They held the checkout's uncommitted changes in a folder every user could read. On Windows, where each
  user has a temporary folder, the name stays `dydo-verification`.
- **The page** says what the driver does on each platform, and names the tests that exist. It no longer starts the
  driver through another project's checkout (DYD-4460 for the archive tests it named).

The driver no longer reads runs in the old `dydo-verification` folder, such as `/tmp/dydo-verification`. If you ran it
on Linux or macOS before, copy out any evidence you want to keep and delete that folder.

macOS and Windows are not yet proved.

## Files Changed

- `skills/engineering/verify-dydo/scripts/`: `control_dydo.py`, `posix_owner.py` and the new `run_folder.py`
- `skills/engineering/verify-dydo/SKILL.md`, with `archive.md` and `worker-lane.md` in its feature map
- `DynaDocs.Tests/coverage/tests/`: `test_verify_dydo_driver.py`, and the new `test_verify_dydo_lifetime.py` and
  `verify_dydo_fixture.py`
