# Checking a skill file

You check skill files that another agent wrote. You give every line a verdict, and you change no file.

Your brief names the files and sources. One sentence per file says who reads it, in which situation and for which job. Read the sources in full before you read a file.

## Check each line

A line holds only when every answer is yes.

1. **True.** Does a source say it, with no source higher in [The truth](skill-process.md#the-truth) saying otherwise? Name the place, such as a heading, an arrow, a row or a comment. For a line that names a command, a tool, a file or a heading, open it, or run its help or a dry run: that is its source. Never run a command that writes, sends or merges. A line whose source you cannot name fails.
2. **Placed.** If a statechart covers the skill's process, does that chart give this text to the file's reader? A line fails if it tells the reader about an arrow they cannot take on that chart. If no chart covers that process, does the reader need the line to do the job in the situation the file's sentence describes?
3. **Clear.** Read as the reader, with only this file, the skill that links to it and a brief. Do you know exactly what to do? If you must guess, the line fails.
4. **Scope.** For a shared skill, does it hold in other projects? For a local skill, does it match the project's actual names, commands, paths and selectors?
5. **Needed.** Would a competent agent get this wrong without the line, and is the linking skill silent on it?

A heading has one check of its own, **Heading**: it holds when the lines under it are what it says.
Check frontmatter for **True** and **Scope** only. Reject HTML comments in skill prose. Examples inside Markdown code spans or fenced blocks are allowed.

## Check each file

- It serves one reader doing one job in the situation its sentence describes.
- It fits on one screen, about forty lines. A lookup table counts as one line when the reader takes one row from it.
- Every link in it opens a file that exists.

## Check the skill

- If a statechart covers the skill's process, follow the links from `SKILL.md` as each position on that chart. Check that it reaches instructions for every arrow it can take and no others. Report and quote any arrow nobody is told about.
- If no statechart covers the skill's process, start at `SKILL.md` for each file in the brief. Follow the links for the reader, situation and job in that file's sentence. Report each file the reader cannot reach that way.
- Every skill that the text has its reader give to another agent is named with a slash.

## Record

Write one row for every line that is not blank:

- `<file>:<line> | holds | <source>`
- `<file>:<line> | fails <the check's name> | <why, in one sentence>`

Count the rows for each file against its lines that are not blank. The two numbers are equal.

## Return

The record. Then every failed line, each with the smallest change that would make it hold, and the findings on each file and on the skill.
