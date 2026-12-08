# ADR 6: Family isolation through a global query filter

Status: **Proposed** · written 2026-12-08 · decided 2026-10-06 (architecture draft 1), detailed in [architecture §2](../../spec/architecture.md#2-data-and-identity)

## Context

- Nothing one family owns may be read or changed by someone in another (DOM-10), and the family comes from the session, never from the request (SEC-06).
- All families share one database and one set of tables. A condition written into each query is only as good as the query that forgets it.

## Decision

- **Every family table, and `family` itself, has an EF Core global query filter** on the context's current family.
- **The family is set once for a context,** from the signed-in person (looked up in the database on each request, M1a task 9) or named by a `mealplanner` command or a job.
- **With no family set, a query throws.** It never falls back to no filter.
- **Writes are checked too,** because a filter guards only reads. The write path ([ADR 5](0005-change-feed-under-a-family-lock.md)) refuses rows of another family, and `family_id` is a concurrency token, so every update and delete that EF Core makes from a tracked record also matches on the family.
- **`IgnoreQueryFilters` is the visible way round,** for code that has to find out which family it is working for, such as opening an invite link.
- A test reads the EF Core model and fails when a family table has no filter.

## Alternatives considered

| Option | Why not |
|---|---|
| A condition in every query | One forgotten condition shows another family's data, and nothing fails. |
| PostgreSQL row-level security | It needs a database role that doesn't own the tables, the family set on every pooled connection and policies in hand-written SQL. It can still be added later as another layer. |
| A database or schema per family | Every family would need its own migrations, and one address could no longer be held to one account (DOM-01). |

## Consequences

- Account and Identity tables belong to no family and aren't filtered.
- Hand-written SQL isn't filtered, so each statement names the family itself. Links across families are still refused by the keys ([ADR 10](0010-family-id-in-every-key.md)).
- One context serves one family. A job that works through several uses one for each.
