---
area: reference
type: reference
explains: ["Rules/**", "Services/DocScanner.cs", "Services/Explains*.cs", "Commands/Check*.cs"]
---

# Writing Documentation

Create a descriptive doc about how code works only when the user asks and the behaviour rarely
changes, is costly to get wrong and would be expensive to reconstruct from code.
This rule excludes updates to existing docs and prescriptive guides, standards and processes.

---

## Frontmatter

Every document requires YAML frontmatter at the top:

```yaml
---
area: guides
type: guide
---
```

### Required Fields

| Field | Values | Description |
|-------|--------|-------------|
| `area` | `understand`, `guides`, `reference`, `general`, `frontend`, `backend`, `microservices`, `platform`, `project` | Which section this doc belongs to |
| `type` | [Built-in types and project additions](#document-types) | What kind of document this is |

### Additional Fields

| Field | When Required | Values |
|-------|---------------|--------|
| `status` | type: decision | `proposed`, `accepted`, `deprecated`, `superseded` |
| `date` | type: decision or changelog | `YYYY-MM-DD` format |
| `applies` | Every new decision | [Principles, axioms or `new-ground`](../project/decisions/_decisions.md#file-format) |
| `weighed` | When a decision resolves a tension | [One entry per resolved tension](../project/decisions/_decisions.md#file-format) |
| `explains` | New descriptive docs | A repository-relative glob or list of globs, e.g. `explains: Services/Auth/**` |

Each glob must match a file. When you change matching code, update the doc in the same change
or state that it still holds. `dydo check --base <ref>` warns if the doc is unchanged.

### Role Context Reads

Role skills name repository-root paths in code spans under `## Must-Reads`; skill resources use
folder-relative links. Frontmatter does not enforce reads.

---

## Document Types

| Type | Purpose | Structure |
|------|---------|-----------|
| `context` | Background information | Overview → Details → Related |
| `concept` | Explain a concept | What → Why → How → Related |
| `guide` | Step-by-step instructions | Goal → Prerequisites → Steps → Verification |
| `reference` | Look-up information | Tables, lists, specifications |
| `hub` | Index page for a folder | Title → Description → Links to contents |
| `decision` | Decision record | Context → Decision → Consequences |
| `pitfall` | Known gotcha | Problem → Symptom → Solution |
| `changelog` | Change log entry | What changed → Why → Impact |
| `folder-meta` | Describe a folder's purpose | Title → Folder description |
| `inquisition` | Record an audit round | Scope → Findings → Dispositions |

To extend these built-in types, put a JSON array of strings in `_system/types.json` under the
configured docs root. With `["runbook"]`, `dydo check` accepts `runbook` and `guide` but rejects
`Runbook`. Names are case-sensitive even when checking one file. Malformed JSON triggers a
warning and leaves only the built-in types.

---

## Naming Conventions

- **Files:** `kebab-case.md` (lowercase, hyphens)
- **Folders:** `kebab-case/` (lowercase, hyphens)
- **Navigation pages:** authored `_folder.md` files where a folder needs navigation
- **Meta files:** `_foldername.md` in direct children of main folders (e.g., `guides/api/_api.md`)

Examples:
- `api-authentication.md` (correct)
- `API Authentication.md` (incorrect)
- `apiAuthentication.md` (incorrect)

---

Temporary feature specs use [Feature Spec Convention](./feature-spec-convention.md) for placement and lifecycle.

## Structure

### Title and Optional Summary

Every document needs an H1 title. The content after it may begin with a section, a list, or an
optional summary:

```markdown
# Title

An optional summary of what this document covers.
```

When useful, a summary helps agents quickly determine if this doc is relevant. Neither `dydo check`
nor `dydo fix` requires one.

**Note:** Folder meta files (`_foldername.md`) are optional authored navigation pages.

### Related Section

End every doc with a Related section:

```markdown
## Related

- [Related Doc](./path/to/doc.md) - Brief description
```

This enables navigation through the documentation.

---

## One Home per Claim

Every claim has one home; everything else points to it. A summary or a built copy names its source, and a change is made at the source.

---

## Links

- **Always use relative paths:** `../folder/file.md`
- **Never use absolute paths:** `/docs/folder/file.md`
- **Link text should be descriptive:** `[Authentication Guide](./auth.md)` not `[click here](./auth.md)`

---

## Validation

Run before committing:

```bash
dydo check              # Find issues
dydo fix                # Auto-fix what's possible
```

### Rules Enforced

| Rule | What It Checks |
|------|----------------|
| Frontmatter | Checks fields and values but skips missing `applies` and `weighed` citations |
| Naming | Files and folders are kebab-case |
| Title | H1 title exists |
| Links | Relative paths, no broken links |
| Navigation pages | Optional authored `_folder.md` pages |
| Folder Meta Files | Optional authored `_foldername.md` pages |

---

## Exploring Docs

Use `dydo graph` to see how a document connects to others:

```bash
dydo graph dydo/understand/architecture.md
```

This shows incoming and outgoing links - useful when updating docs to ensure you haven't broken connections.

---

## Related

- [dydo Commands Reference](./dydo-commands.md) - Full command documentation
