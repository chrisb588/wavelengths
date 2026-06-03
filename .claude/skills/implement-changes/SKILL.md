---
name: implement-changes
description: Use after implementing a feature or making a change to update ERD.md, FEATURES.md, SETUP.md, and USECASE.md so they stay in sync with what was built, then record the change in AUDIT.md. Invoke explicitly ("implement changes", "/implement-changes") or as the wrap-up step after any development work.
---

# Implement Changes — Documentation Sync

After building or changing anything in Wavelengths, run this skill to keep the
documentation in sync with the code. Follow the steps in order.

## Step 1 — Identify what changed

Before touching any docs, establish what was actually built or changed in the
current session:

- Review the conversation for features built, APIs added, entities changed, or
  commands updated.
- Run `git diff HEAD` (or `git diff <base>`) to confirm the file-level scope.
- If nothing has changed, stop here — do not create spurious documentation updates.

## Step 2 — Update USECASE.md (if use cases changed)

Read `USECASE.md`. Apply corrections or additions **only if**:

- A new use case was implemented that is not yet described.
- An existing use case was changed in scope, actors, or flow.
- An exception or alternative flow was added or removed.

Do not rewrite stable use cases. Make surgical edits: add a new `### UC-XX`
block, or adjust the bullets that changed. Keep the existing ID sequence and
numbering.

## Step 3 — Update ERD.md (if the schema changed)

Read `ERD.md`. Apply corrections **only if** entities, attributes, relationships,
or constraints were added, renamed, or removed in this change.

- New entity → add a table entry with all columns, types, and constraints.
- Removed column → strike or delete it from the relevant table.
- Relationship change → update the cardinality or delete-behavior line.
- New enum value → add it to the enum listing.

Do not reformat stable parts of the ERD. Keep the diagram style consistent with
what is already there.

## Step 4 — Update FEATURES.md (if MVP scope changed)

Read `FEATURES.md`. Apply corrections **only if**:

- A feature bullet was completed and should be ticked or noted as done.
- A new sub-feature was added that is in scope but wasn't listed.
- A feature was descoped or deferred.

Do not rewrite the purpose or structure of `FEATURES.md`. It is a planning
document; only update it when the agreed plan genuinely shifted.

## Step 5 — Update SETUP.md (if setup steps changed)

Read `SETUP.md`. Apply corrections **only if**:

- A new tool, package, or environment variable is required to run the app.
- An existing step is now wrong (e.g., a migration name changed, a command moved).
- A new migration was added and the `dotnet ef database update` step needs noting.

Do not add noise. SETUP.md should stay terse — first-time setup only.

## Step 6 — Run audit-changes

Once all documentation corrections are made (or confirmed as unchanged), invoke
the `audit-changes` skill to record the change in `AUDIT.md`.

This is the final step. The audit entry should reference the exact use cases,
files, and test counts affected — the doc updates in Steps 2–5 provide that
context, so complete them first.
