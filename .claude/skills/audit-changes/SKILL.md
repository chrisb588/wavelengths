---
name: audit-changes
description: Use after implementing a feature or making a change to record and summarize it in AUDIT.md — the project's running audit and todo list. Captures what was added/changed (with files, tests, and commits), ticks off completed MVP features, and tracks what still needs building. Invoke explicitly ("audit the changes", "/audit-changes") or as the wrap-up step after development work.
---

# Audit Changes

Keep `AUDIT.md` (project root) current. It is the single place an agent or human
can read to learn **what has been built, what changed, and what remains** without
replaying git history. Follow the steps in order.

## Step 1 — Determine the scope of the audit

Figure out *what* you are recording before writing anything.

- If you just finished a change in this session, that is the scope.
- Otherwise inspect the repository to find unrecorded work:

  ```bash
  git log --oneline -15        # recent commits
  git status --short           # uncommitted changes
  git diff                     # staged + unstaged detail when needed
  ```

- Compare against the **Completed** section of `AUDIT.md`. Anything in git but
  not yet in `AUDIT.md` is in scope. Do not re-record entries already present.

## Step 2 — Load the canonical scope

So the audit stays aligned with the agreed plan, read:

1. **`FEATURES.md`** — the MVP feature list. This is the source of truth for the
   **Remaining / TODO** checklist; every area maps to a status.
2. **`USECASE.md`** — to cite the **use case ID(s)** (e.g. UC-01) a change
   implements, when applicable.

## Step 3 — Read (or create) AUDIT.md

Read the current `AUDIT.md`. If it does not exist, create it from the template in
**Appendix A**, seeding the **Remaining / TODO** checklist from `FEATURES.md`
(everything unchecked) and a **Status at a glance** row per feature area.

## Step 4 — Summarize the change

Write a concise entry. Be specific but do not paste diffs or restate git history
line by line. For each feature or change capture:

- **What** — one or two sentences on the behavior added or changed.
- **Why** — the reason, when not obvious (a bug, a Spotify constraint, a refactor).
- **Use case(s)** — the `UC-xx` IDs covered, if any.
- **Key files** — the handful of files that matter (controllers, `Program.cs`,
  entities, configs), not every touched file.
- **Tests** — what is covered and the passing count, or "none" with a reason.
- **Commits** — the short SHA(s), when the work is committed.

## Step 5 — Update AUDIT.md

1. **Completed** — add the new entry at the **top** (reverse-chronological),
   grouped under its feature area heading.
2. **Status at a glance** — update the feature's status: `Not started` →
   `In progress` → `Done`. A feature is `Done` only when its main flow **and**
   use-case exceptions are implemented and tested.
3. **Remaining / TODO** — tick `[x]` items now fully built; leave partial work as
   `[ ]` with a short note. Add any newly discovered work as new `[ ]` items.
4. **Known gaps & follow-ups** — record anything deferred, worked around, or
   noted as needing revisiting (e.g. "Spotify app still in Development mode —
   users must be allowlisted").
5. Bump the **Last updated** date at the top to today's date.

## Step 6 — Keep it lean

- One source of truth: do not duplicate prose already in `FEATURES.md` /
  `USECASE.md`; reference IDs instead.
- Prune or merge stale entries rather than letting the file grow unbounded.
- Do not commit `AUDIT.md` automatically unless the user asks; if committing, use
  the `commit-message` skill (`docs:` type).

---

## Appendix A — AUDIT.md template

```markdown
# Wavelengths — Project Audit

> Running record of what has been built, what changed, and what remains.
> Maintained via the `audit-changes` skill. Read this first to catch up.

**Last updated:** <YYYY-MM-DD>

## Status at a glance

| Feature area              | Status      | Notes                         |
|---------------------------|-------------|-------------------------------|
| Accounts & Authentication | Not started |                               |
| Chat Forums               | Not started |                               |
| Joining Forums            | Not started |                               |
| Inviting People           | Not started |                               |
| Sharing Music in Chat     | Not started |                               |
| Profiles                  | Not started |                               |

## Completed

_Reverse-chronological. Newest entries at the top of each feature area._

## Remaining / TODO

_Seeded from FEATURES.md; tick items as they ship._

- [ ] Accounts & Authentication
- [ ] Chat Forums
- [ ] Joining Forums
- [ ] Inviting People
- [ ] Sharing Music in Chat
- [ ] Profiles

## Known gaps & follow-ups

_Deferred work, workarounds, and things to revisit._
```
