# ADR 10: Family id in every key and foreign key

Status: **Proposed** · written 2026-12-08 · decided 2026-10-13 ([architecture review](../../spec/architecture-review.md), detailed in [architecture §2](../../spec/architecture.md#2-data-and-identity)); the two records for a person and the labels from the [M1a plan](../plan/M1a.md#decisions), D6 and D13

## Context

- Nothing one family owns may be read or changed by someone in another (DOM-10, SEC-06).
- A query filter on reads ([ADR 6](0006-family-isolation-through-a-query-filter.md)) can't stop a link: a row of one family can hold the id of another family's record, and hand-written SQL, such as the grocery upsert, goes round the filter.
- A person can leave or be removed and keeps their account (ACC-51, ACC-54), while records still say who changed them.

## Decision

**Keys**
- The primary key of a family table is `id` alone.
- Every family table also has a unique key `(family_id, id)`, and every foreign key between family tables uses it. PostgreSQL then refuses a row that links across families, whatever the code does.
- Every family table's `family_id` is a foreign key to `family` that cascades on delete, so deleting a family can't leave a table behind.
- `tombstone` is the one exception to the `(family_id, id)` key. It is keyed on `(family_id, entity, id)` and nothing links to it.
- A test reads the EF Core model and holds every table to these rules, so a new table is checked without anyone listing it. The tables that belong to no family are the ones it has to name.

**A person has two records**
- `account` is the sign-in and belongs to no family. Its normalised email is unique.
- `person` is the membership of a family. An account has at most one (DOM-01).
- The owner is a flag on `person`, with a unique index on `family_id` over the owners only, so a family has at most one (DOM-02).
- The database refuses to delete an account that still has a person, so deleting an account can't silently take a person out of a family.

**Who did it is a label, not a link**
- `updated_by` and `invited_by` hold a person's id and have no foreign key. Empty means the system: a `mealplanner` command or a background job.
- The write path (M1a task 5) sets them from the session, never from a request (SEC-06).

## Alternatives considered

| Option | Why not |
|---|---|
| The query filter alone | It guards what a query reads, not what a row points at, and SQL written by hand has no filter. |
| `(family_id, id)` as the primary key | Two families could then hold the same id. A client-made id that already exists anywhere is refused by the primary key ([architecture §2](../../spec/architecture.md#2-data-and-identity)). |
| One record for the sign-in and the membership | Someone with no family would be a family record without a family, which every rule above would have to allow for. |
| An owner column on `family` | A circle: the family points at a person whose key includes the family. |
| A foreign key for `updated_by` and `invited_by` | A plain one blocks removing a person. `ON DELETE SET NULL` on a composite key would empty `family_id` too, and PostgreSQL's form that names the columns needs hand-written SQL that EF Core's model doesn't describe. |

## Consequences

- Every link between family tables carries `family_id`, in the table and in the model.
- The database allows a family with no owner. That happens between `create-family` and the owner accepting the invite, and DOM-02 holds from then on.
- A label can name a person who is gone, and the screen then says "someone".
