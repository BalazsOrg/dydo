# Example sources

The made-up records the worked examples in `writing-for-humans` link to, so a reader of the
examples can check each claim against its source. The identifiers belong to a fictional project.

## ACME-812

Export ticket. Add a CSV export to the reports page. Acceptance: the export is on by default for
every user.

## ACME ADR 14

Decision Record, feature flags. A new user-visible feature ships behind a flag that is off by
default for its first release. The flag is removed in the release after, and the feature is then
on for every user.

## ACME-865

Release ticket for 2.3. Original plan: the CSV export is finished and on for every user in 2.3.
Release 2.3 is not cut until the user decides how the export ships.

Update, after the user chose the flag: the CSV export ships in 2.3 behind a flag, off by default.
The release notes say how to turn it on.

## ACME export diff

Adds the CSV export and its flag, off by default. Writes no data and runs no migration. Turning
the export on is one line: the flag's default in `flags.yml`.
