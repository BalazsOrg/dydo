# Archive before deletion and restore

Launch and doctor a fresh candidate with `verify-dydo`, then drive `--journey archive`.
The driver owns a disposable repository and linked worktree, stages one file version,
changes its working bytes, adds ignored binary data and an empty directory, and runs the actual
archive command. It checks a nonempty complete entry, lists it, expires source reflogs, runs
`git gc --prune=now`, restores and checks both versions, files, directories and primary tip.
The raw argv, exits and `archive-roundtrip.json` stay in RUN/evidence after cleanup.

This route proves local recovery on the platform it runs on. The `Archive*Tests` and `Clean*Tests`, with `FormerCleanTests` for the entries the
former `dydo clean` left, own eligibility, reserves, corruption, races, retention, guards and remote
create-only policy. Local bare-remote tests inject GitHub eligibility. A T3 worktree
is left to T3: the archive commands change nothing there, say so and exit 0, which `ArchiveProtectionTests` proves.
