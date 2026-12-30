---
type: config
---

# Files Off-Limits

This file defines two global path tiers for all AI agents, regardless of role: **off-limits**
paths, which an agent's file tools and the usual shell commands may not open, and **protected** paths,
which they may read but not write or delete. Both bind on every caller, Claude and Codex alike.

**Off-limits does not keep a secret safe.** The guard refuses a file tool or a shell command it knows,
such as `cat`, `grep` or `cp`, when the call names the file. Two kinds of call pass and can print or
copy what is in it:

- one that does not name the file: a search of the folder around it (`grep -r KEY .`, `rg KEY`, a Grep or
  Glob without that path), `cat sub/*`, a copy of its folder, or a script;
- a command the guard has no rule for, even when it names the file: `sort .env`, `base64 .env`,
  `sudo cat .env`, `git add -f .env`.

A pattern with a folder in it holds only for a path written from the project root or in full. Both tiers
stop accidents. Keep a secret no agent may see out of every folder an agent can read.

## Syntax

- Patterns are listed in the code blocks below
- Glob patterns supported: `*` matches within directory, `**` matches across directories
- Lines starting with `#` are comments
- Patterns are case-insensitive on every platform

## Default Patterns

```
# ============================================================
# Secrets and Credentials
# ============================================================

# Environment and secrets
# .env* matches .env, .env.local, .env.development, .env.production, .env.test, etc.
.env*
**/secrets.json
**/secret.json
**/secrets.yaml
**/secrets.yml

# Credentials and keys
**/credentials.*
**/credential.*
**/*.pem
**/*.key
**/*.pfx
**/*.p12
**/*.jks
**/*.keystore
**/id_rsa
**/id_rsa.pub
**/id_ed25519
**/id_ed25519.pub
**/id_ecdsa
**/id_dsa
**/.ssh/config
**/.ssh/known_hosts
**/.ssh/authorized_keys

# API keys and tokens
**/api-key*
**/apikey*
**/*.secret
**/token.json
**/tokens.json
**/.token
**/.tokens

# Database credentials
**/database.yml
**/database.yaml
**/db.json
**/db-config.*
**/.pgpass
**/.my.cnf

# Cloud provider configs
**/.aws/credentials
**/.aws/config
**/.azure/**
**/.gcloud/**
**/.config/gcloud/**
**/service-account*.json
**/serviceaccount*.json

# CI/CD secrets
**/*secret*.env
**/secrets/**
**/.secrets/**

# Package manager tokens and configs
**/.npmrc
**/.yarnrc
**/.pypirc
**/pip.conf
**/.nuget/NuGet.Config
**/.gem/credentials
**/.composer/auth.json
**/gradle.properties

# Docker secrets
**/.docker/config.json
**/docker-compose*.secrets.*

# Kubernetes secrets
**/*-secret.yaml
**/*-secret.yml
**/kubeconfig
**/.kube/config

# Terraform state (may contain secrets)
**/*.tfstate
**/*.tfstate.backup
**/.terraform/**

# IDE and editor secrets
**/.idea/dataSources.xml
**/.vscode/settings.json

# Application-specific
**/config/master.key
**/config/credentials.yml.enc
**/.master_key
```

---

## Protected Patterns

Every agent may read the paths listed here, and none should write them. `Edit`, `Write`,
`NotebookEdit` and a shell command the guard knows as a write, such as `rm`, `mv`, `cp`,
`sed -i`, `chmod` or a redirect, are blocked when the call writes the path from the project
root or in full. **A command the guard has no rule for passes, even when it names the file:**
`git rm`, `git checkout --`, `sort -o`, `dd of=`, `curl -o`. Read these paths with `Read`,
`cat` or `head`. Two
kinds of code whose file operations the command does not show are refused whatever they
touch: inline interpreter code in these spellings only (`python -c`, `node -e`, `ruby -e`,
`perl -e`, `php -r`; `python3.12 -c` and `node --eval` pass) and
a Python program on stdin (`python -`, or `python` with no script while a heredoc,
here-string, pipe or `<` redirection feeds it), also when a runner's `run` subcommand
starts it (`uv run python -`, `poetry run python3 -`, `cat x.py | uv run python`). Only
one runner is followed: Python behind a runner with no `run` subcommand (`uvx python -`,
`pyenv exec python -`) or behind a second runner that `run` starts (`uv run poetry run
python -`) is not recognised. Any other
interpreter reading a program from stdin (`node - <<'EOF'`, `cat x.js | node`) is not
followed, like a script file, which runs
with its own file operations unchecked, so the tier stops accidents, not a deliberate route
around it. These are
dydo's own system files: agents read them to orient themselves and never write them directly,
and the user owns their content. dydo's own commands still rewrite what they manage -
`dydo index` refreshes unedited generated navigation and keeps authored pages. `dydo init` and
`dydo adopt` write `dydo.json`. `dydo fix` reports missing scan exclusions and leaves the configuration alone. Whitelist entries do not apply to this section.

```
# DynaDocs entry point - every entry prompt tells agents to read it
dydo/index.md

# The guard's own configuration - this file
dydo/files-off-limits.md

# Project configuration, including the guard's own nudges
dydo.json
```

---

## Whitelist

Paths listed here are **exceptions** to the off-limits patterns above.
Use this for safe template files or test fixtures.

```
# Example: .env.example is a template, not real secrets
.env.example

# Test fixtures that look like secrets but aren't
# tests/fixtures/secrets.json
```

> **Warning:** Be careful with wildcards in whitelist patterns.
> A pattern like `tests/**/*.example` is fine, but `**/secrets.*` would defeat the purpose.

---

## Notes

- The `dydo check` command validates that literal paths (without wildcards) exist
- Add project-specific sensitive files below the default patterns
- These restrictions apply to ALL agents, including implementers
- Configure in this file; the tiers apply to every caller
