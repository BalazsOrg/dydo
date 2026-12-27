# Comment cases

Cases for dydo's comment rule (DR 074). Each comment leads a public declaration of a project whose IsPackable is true, so a doc comment sits on the published surface. expect is pass, or the reason the rule reports: form, reason, surface, summary-lines, tag-lines, tag, path, file-line, hash or time-word. from names where the case came from. regraded says why a case expects otherwise than its source did. only names the one language a case applies to: cs for C#, ts for JavaScript and TypeScript.

- `allowed.json`: the comment passes.
- `urls.json`: the comment passes, and holds a URL or a mail address.
- `reasons.json`: 154 reasons an adopter could write, with the verdict of each. It keeps the
  balance visible: almost all of them pass.
- `lookalikes.json`: ports, times, identifiers, escapes and calls that look like something banned.
- `limits.json`: the comment passes though it holds a path, a short commit hash beside a `#` or `-`,
  or a line number after a file name the rule does not know. The lint reports only clear cases, and
  review catches these.
- `forms.json`: the comment is no allowed form, or its form is wrong.
- `content.json`: the comment holds a path, a `file:line`, a commit hash or a time word.
