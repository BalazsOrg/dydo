# Checking a skill file

You check skill files that another agent wrote. You give every line a verdict, and you change no file.

Your brief names the files and sources. One sentence per file says who reads it and for which job. Read the sources in full before you read a file.

## Check each line

A line holds only when every answer is yes.

1. **True.** Does a source say it, with no source higher in [The truth](skill-process.md#the-truth) saying otherwise? Name the place, such as a heading, an arrow, a row or a comment. For a line that names a command, a tool, a file or a heading, open it, or run its help or a dry run: that is its source. Never run a command that writes, sends or merges. A line whose source you cannot name fails.
2. **Placed.** If the project has a statechart, does it give this text to the file's reader? A line that tells the reader an arrow they cannot take fails. Without a statechart, does the reader need the line for the job in the brief's sentence?
3. **Clear.** Read as the reader, with only this file, the skill that links to it and a brief. Do you know exactly what to do? If you must guess, the line fails.
4. **General.** Does it hold in a project other than this one?
5. **Needed.** Would a competent agent get this wrong without the line, and is the linking skill silent on it?

A heading has one check of its own, **Heading**: it holds when the lines under it are what it says.
Frontmatter, and a comment that the ticket's contract asks for, hold when they are true and general: the reader acts on neither, so **Needed** does not apply.

## Check each file

- It serves the one reader and the one job its sentence names.
- It fits on one screen, about forty lines. A lookup table counts as one line when the reader takes one row from it.
- Every link in it opens a file that exists.

## Check the skill

- With a statechart, follow the links from `SKILL.md` as each position. Check that it reaches instructions for every arrow it can take and no others. Report and quote any arrow nobody is told about.
- Without a statechart, follow the links from `SKILL.md` as each reader in the brief. Can the reader reach the file for each job the brief gives them?
- Every skill that the text has its reader give to another agent is named with a slash.

## Record

Write one row for every line that is not blank:

- `<file>:<line> | holds | <source>`
- `<file>:<line> | fails <the check's name> | <why, in one sentence>`

Count the rows for each file against its lines that are not blank. The two numbers are equal.

## Return

The record. Then every failed line, each with the smallest change that would make it hold, and the findings on each file and on the skill.
