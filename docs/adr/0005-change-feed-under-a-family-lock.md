# ADR 5: Change feed with a per-family counter under a row lock

Status: **Proposed** · written 2026-12-08 · decided 2026-10-06 (architecture draft 1, kept by the [architecture review](../../spec/architecture-review.md)), detailed in [architecture §2](../../spec/architecture.md#2-data-and-identity) and [sync contract §1](../../spec/sync-contract.md#1-change-counter)

## Context

- A phone catches up by asking for what changed after the last position it saw, and it may never miss a change, even when two people save at the same moment (SYNC-32).
- A number handed out before a transaction commits can be committed out of order: change 41 commits after change 42, and a phone that has already pulled 42 never sees 41.
- A deleted record has to disappear from the phones that hold it.

## Decision

- **Every write of a family starts by locking its row** (`SELECT … FOR UPDATE`), then takes the next value of the family's change counter. Every record the transaction changes gets that one value and who wrote it, and every record it deletes leaves a tombstone with the same value. Background jobs and `mealplanner` commands do the same.
- **There is one way to do it in code:** `WriteAsync` on the database context, and `CreateFamilyAsync` for a new family, which has no row to lock yet. `SaveChanges` refuses a family's rows outside them.
- **A write starts with nothing loaded** and reads inside the transaction, so it sees the family as it is once the lock is held.
- **A record's counter is also its EF Core concurrency token,** so an online edit based on an older value is refused and no version column is needed (SYNC-20).

## Alternatives considered

| Option | Why not |
|---|---|
| A database sequence | It hands values out before the commit, which is the problem above. |
| An `updated_at` time on each record | Two writes can have the same time, and a time read before the commit is out of order in the same way. |
| Database triggers that stamp the rows | The rule would live in hand-written SQL that EF Core's model doesn't describe, and the person who wrote would have to be passed to the database. |
| Reading the database's replication log | More to run and watch, for the writes of one family. |

## Consequences

- The writes of one family run one at a time. A family is at most 12 people (LIM-11), but nothing slow, such as sending an email, may happen inside a write.
- A failed write changes nothing, the counter included.
- `ExecuteUpdate`, `ExecuteDelete` and hand-written SQL don't pass through `SaveChanges`, so they stamp nothing and leave no tombstone. A change a phone must hear about can't be made that way until the write path hands the statement its counter value.
- Rows that the database deletes through a cascade leave no tombstone unless EF Core had loaded them. A table whose rows can go that way has to be dealt with when it arrives.
