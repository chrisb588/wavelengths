---
name: commit-message
description: Use when writing or reviewing a git commit message for this project. Enforces the Conventional Commits v1.0.0 specification — correct type prefix, optional scope, description, body, and footer rules including BREAKING CHANGE.
---

# Commit Message Guide

Follow the [Conventional Commits v1.0.0](https://www.conventionalcommits.org/en/v1.0.0/) specification exactly.

## Format

```
<type>[optional scope]: <description>

[optional body]

[optional footer(s)]
```

## Types

| Type       | When to use                                      |
|------------|--------------------------------------------------|
| `feat`     | New feature (MINOR semver bump)                  |
| `fix`      | Bug fix (PATCH semver bump)                      |
| `docs`     | Documentation only                               |
| `style`    | Formatting, whitespace — no logic change         |
| `refactor` | Code change that is neither a fix nor a feature  |
| `perf`     | Performance improvement                          |
| `test`     | Adding or correcting tests                       |
| `build`    | Build system or external dependency changes      |
| `ci`       | CI configuration changes                         |
| `chore`    | Anything else that doesn't modify src or tests   |

## Rules (must follow all)

1. `type` is **required**. Must be a lowercase noun from the table above.
2. `scope` is optional. A noun in parentheses naming the affected area, e.g. `feat(forums):`.
3. A colon and single space after type/scope is **required**: `feat: ` not `feat:description`.
4. `description` is **required** immediately after the colon-space. Lowercase, imperative mood, no trailing period.
5. `body` is optional. Separate from description with one blank line. Explain *why*, not *what*.
6. `footer(s)` are optional. Each on its own line after a blank line, using git trailer format: `Token: value` or `Token #value`.
7. `BREAKING CHANGE:` footer **or** `!` after the type/scope marks a breaking change (MAJOR semver bump). Both are valid; they may appear together.

## Breaking change examples

```
feat!: drop support for SQLite in production builds

feat(auth)!: replace session cookies with JWT

BREAKING CHANGE: existing sessions are invalidated on upgrade
```

## Good examples for this project

```
feat(forums): add thread creation endpoint
fix(auth): redirect to login when Spotify token expires
refactor(core): extract SpotifyClient into Core/Services
docs: update SETUP.md with EF Core migration steps
chore: add .gitignore for dotnet artifacts
```

## What to avoid

- Do not start the description with a capital letter (`Add` → `add`).
- Do not end the description with a period.
- Do not use vague descriptions (`fix stuff`, `updates`, `wip`).
- Do not omit the space after the colon.
- Do not use a type outside the table above without a clear reason.

## Co-author footer

When Claude Code writes the commit, always append:

```
Co-Authored-By: Claude Sonnet 4.6 <noreply@anthropic.com>
```
