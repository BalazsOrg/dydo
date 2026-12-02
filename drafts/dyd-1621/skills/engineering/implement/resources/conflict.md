# Conflict

Two branches changed the same code.

**Done when** each hunk keeps both sides' intended behaviour, and you have written that intent down hunk by hunk.

**Ways to get there**

- Read both sides, and what changed since the source was reviewed, before you resolve a hunk.
- A resolution that refactors leaves the code no worse than either side.
- A hunk that needs a decision neither side made is a call, not a resolution: stop on that hunk.
