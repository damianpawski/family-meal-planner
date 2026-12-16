# Plan: M1a Join and sign in

Draft 2 · 2026-12-04 (changes from a review of the plan and the author's decisions of the same day, D17; draft 1 was 2026-12-03) · agreed by the author on 2026-12-04, with additions from the push review on 2026-12-07 · milestone: [M1a](../../spec/milestones.md#m1a-join-and-sign-in) · built from [architecture.md](../../spec/architecture.md), after the [M0 plan](M0.md).

**Goal:** a family exists, its people join only by email invite and sign in, and nothing one family owns can be reached from another.

**Requirements:** [DOM-01](../../spec/spec.md#03-rules-that-are-always-true), DOM-02, DOM-10, DOM-24 (set at creation), [ACC-01](../../spec/spec.md#22-who-can-do-what), ACC-02 (invite, cancel), ACC-04, [ACC-10](../../spec/spec.md#23-creating-a-family), ACC-11, [ACC-20](../../spec/spec.md#24-joining-a-family) to ACC-22, [ACC-30](../../spec/spec.md#25-signing-in-codes-and-passwords), ACC-32, ACC-35, [ACC-50](../../spec/spec.md#27-managing-the-family-owner) (the list and invites), ACC-54, [LIM-08](../../spec/spec.md#03b-limits), LIM-11, LIM-12, LIM-17 (email), [SEC-01](../../spec/spec.md#81-input-safety), SEC-03, SEC-04, SEC-06, SEC-07, SEC-10, and three new ones that task 1 writes into chapter 8, ASSIST-01 to ASSIST-03, and a new limit, LIM-18 (the longest password), which task 1 adds to 0.3b.

**Scenarios:** Joining by email invite · Only the owner can invite.

## Progress

Each task's own pull request marks its row done, so the row reaches `main` together with the task's work ([conventions](../conventions.md#branches-and-pull-requests)). This plan is committed with task 1's pull request, once the author has agreed to it. M1a as a whole is accepted under [Acceptance](#acceptance).

| Task | Status | Pull request |
|---|---|---|
| 1. Spec: accessibility rules, the password limit and ACC-43 | Done | #24 |
| 2. Chapter 8: the terms text (ACC-22) | To do | |
| 3. EF Core 11 | Done | #25 |
| 4. Accounts, families, people and invites: tables and keys | Done | #26 |
| 5. The write path and family isolation | Done | #27 |
| 6. Request rules and the abuse harness | Done | #28 |
| 7. Email and the public base URL | Done | #29 |
| 8. Invites and `create-family` | Done | #30 |
| 9. The session: sign in, sign out, who am I | Done | #37 |
| 10. Accepting an invite | To do | |
| 11. Managing the family: the owner's invite endpoints | Done | #38 |
| 12. `seed-demo` and deleting a whole family | To do | |
| 13. The client: signed-in state, sign in and not in a family | To do | |
| 14. The client: accept an invite | To do | |
| 15. The client: Manage family | To do | |
| 16. The two scenarios, and the acceptance pass | To do | |

Tasks run in order, with two exceptions. Task 3 can swap places with tasks 1 and 2. Task 2 waits for the author's text, and tasks 10 and 14 need it (first its version, then the screen), so task 10 doesn't start before task 2 has merged; tasks 11 and 12 don't need it and can go first. Tasks 6, 9 and 13 are the biggest; each is planned as two or three commits, so none passes about 400 changed lines ([conventions](../conventions.md#commits)).

## Decisions

| #   | Decision | Recorded in |
| --- | --- | --- |
| D1  | **Backups keep 30 daily snapshots and nothing older** (the author, 2026-12-03, closing [open point 6](../../spec/milestones.md#open-points-for-the-author)). Deleted data is removed from the app and its database at once (D17) and is gone from the backups within 30 days, so the terms say so in one sentence and have no year to explain. The 12 monthly snapshots go: architecture 5 and M4a's scope change in task 1. The author confirmed this again on 2026-12-04, when a note proposed keeping 12 months instead. | spec decisions log, architecture 5 |
| D2  | **The author writes the terms text** (2026-12-03). Task 2 only gives it a place in chapter 8 and checks it against what the spec already promises. The accept-invite screen (task 14) waits for it. | spec 8.3 |
| D3  | **Accessibility rules stay simple** (the author, 2026-12-03, "keep it simple"): the three the milestone names, tap size, contrast and what TalkBack reads. axe keeps checking everything else. The ids are `ASSIST-01` to `ASSIST-03` (the author, 2026-12-04). Not `A11Y-…`, because the commit check accepts only letters before the dash ([F4](../review/push-review.md#part-1-fixed-checks)); not `ACCESS-…`, because it starts with `ACC`, the accounts chapter's prefix, and a search for `ACC-` or a test name would blur the two. | spec 8.2 |
| D4  | **The screens are built without designs** (the author, 2026-12-03), as [milestones.md](../../spec/milestones.md#how-each-milestone-is-accepted) allows ("Designs"): plain screens from the spec, accepted on the phone, with visual baselines recorded only once accepted ([M0 D5](M0.md#decisions)). | this plan |
| D5  | **EF Core moves to 11 in task 3.** [ADR 13](../adr/0013-snake-case-database-names.md) says to check this when M1a starts, and the check is met: `EFCore.NamingConventions`, the Npgsql provider and the Identity store for EF Core all have 11.0.0 releases (read from nuget.org on 2026-12-03, with their dependency lists), each needing EF Core 11. The ADR's condition applies: the whole suite passes and a migration generated afterwards is empty. Dependabot's pull request #8 moves only EF Core's own packages, with its checks red, while the packages on top of them are still on 10.x; this task moves them together and replaces it. | ADR 13 (dated note) |
| D6  | **A person has two records.** `account` is the sign-in (ASP.NET Core Identity, no role tables) and belongs to no family. `person` is the membership: family, display name and, from M1b, the profile. A removed person keeps the account and loses the `person` row, so "signed in with no family" ([ACC-54](../../spec/spec.md#27-managing-the-family-owner)) is a real state, and the removal is what the change feed's tombstone records from M2a. The owner is a flag on `person` with a partial unique index per family: a column on `family` would make a circle with the `(family_id, id)` keys. | ADR 10 |
| D7  | **Own endpoints on `UserManager` and `SignInManager`, not `MapIdentityApi`.** The built-in set includes open registration, which ACC-20 forbids, and bearer tokens, which [ADR 2](../adr/0002-one-origin-cookie-auth.md) rules out. | this plan |
| D8  | **An invite link carries its token in the URL fragment** (`/join#<token>`), and only the token's hash is stored. [Architecture 5](../../spec/architecture.md#5-other-infrastructure) says a token is never part of a URL path. A query string can end up in traces and in the logs of the tunnel or a proxy; a fragment is never sent to the server. The page reads it, posts it in the body, and then removes it from the address bar with `history.replaceState`, so it doesn't stay on screen or in that history entry. | this plan |
| D9  | **Every link in an email is built from the `PublicBaseUrl` setting,** never from the request's `Host` header, which a caller controls. Locally it is the tunnel's URL, so an invite opened on the phone doesn't point at localhost. | this plan |
| D10 | **Email is sent after the write commits,** never while the family lock is held: a slow mail server would stall every write of the family. A failed send is reported and the invite stays, to be resent. | this plan |
| D11 | **New packages:** the Identity store for EF Core (task 4, MIT), MailKit with MimeKit (task 7, MIT; chosen in [architecture 5](../../spec/architecture.md#5-other-infrastructure)), and `Microsoft.Extensions.TimeProvider.Testing` for `FakeTimeProvider` (task 9, test projects only, MIT). Each commit says why the platform isn't enough and commits its lock files. If the licence check refuses a package that arrives with one of them, the task stops and asks. | [ADR 12](../adr/0012-licence-and-supply-chain.md) |
| D12 | **Shared request types and limits live in a small `MealPlanner.Contracts` project** (the author, 2026-12-09, open point 2): the server and the client check the same numbers ([architecture 4](../../spec/architecture.md#4-auth)), and the client may not depend on server code. Task 6 checked that the server's validation generator finds request records in it, and it does. A generator only finds the types of the endpoints in its own project, so the integration tests call `AddValidation()` themselves for the request types of their test endpoints. It is in architecture 1. | architecture 1 |
| D13 | **`updated_by` and `invited_by` are labels, not links.** Each holds a person's id and has **no foreign key.** A key to `person` would block removing a person (M1b, ACC-51), and `ON DELETE SET NULL` on a composite `(family_id, …)` key would also empty `family_id`; a column-list `SET NULL` would need hand-written SQL that EF Core's model doesn't describe. A stamp that names a removed person is harmless: the screen says "someone". Empty means the system: a `mealplanner` command or a background job, which have no signed-in person. The write path sets the label from the session, never from a request (SEC-06). | ADR 10 |
| D14 | **Mailpit is never put behind the tunnel.** The tunnel is anonymous, so anyone with its address could read every invite token in the inbox. Mailpit stays on the laptop; for the phone, the author copies the invite link from Mailpit on the laptop to the phone. The link itself points at the tunnel (D9). | this plan, README |
| D15 | **Passwords and invite tokens are not text.** SEC-03's trimming and stripping would silently change a password or break a token, so they are a separate `Secret` type that is never trimmed or stripped. A password is put into NFC before it is checked or hashed, and its length is counted in Unicode code points (the author, 2026-12-07), with LIM-18 as the maximum (D17). A token is used exactly as sent, and must have the shape of one (43 URL-safe characters, from 32 random bytes) before it is hashed, so a long one is refused at once. | SEC-03, spec decisions log |
| D16 | **The terms version has one home in code:** `TermsVersion.Current` in `Contracts`, equal to the version line of spec 8.3, which task 2 writes. A test keeps the two equal, and another keeps the screen's text equal to the spec's. | this plan |
| D17 | **Decided by the author on 2026-12-04:** (1) **a password is at most 128 characters** (LIM-18, a new row in 0.3b). ACC-32 sets only a minimum, and the 64 KB request limit would still let a 60,000-character password reach the hasher, which spends CPU on whatever it is given; 128 is far above what anyone types and holds a password manager's output. The length is counted in Unicode code points (D15, changed on 2026-12-07 from counting as a person sees it), and the form's checklist shows the limit. (2) **The session cookie is renewed on every request, with no change to ACC-35.** The default sliding expiry renews only after half the cookie's life, so a phone last used 14 days ago would lose its session 16 days later, not 30, and break SYNC-50 without anyone noticing. The cost is a `Set-Cookie` header of a few hundred bytes on each authenticated response; nothing caches those responses. A "renew when a day old" rule would make the window 29 to 30 days and need ACC-35 reworded, so it is revisited only if a measurement shows a problem. (3) **ACC-43 says "at once".** Deleting an account removes the person's data in one transaction, with no scheduled purge and no half-deleted state to build or test, and it is kinder than "within 30 days". The wording says "removed at once from the app and its database", not "everywhere", so the claim stays true: the backups are covered by D1, in one sentence of the terms. A dish the person added stays in the recipe box and shows "a former member" where their name was. | spec 0.3b, ACC-43, task 9 |

## Tasks

One branch and one pull request per task, named `m1a/01-…`. Test names start with the spec id they prove, for example `ACC_22_accepting_creates_the_account_and_signs_the_person_in`. Every task that adds an endpoint adds its abuse cases (SEC-10) in the same pull request, from task 6 on, or the suite fails.

### 1. Spec: accessibility rules, the password limit and ACC-43

Documents only.
- **Section 8.2, Accessibility,** with three MUSTs, drafted for the author to rewrite: `ASSIST-01`, every control that can be tapped is at least 48 × 48 CSS px (the theme's `--tap-size` is already 3 rem); `ASSIST-02`, text has a contrast of at least 4.5:1, and large text and the edges of controls 3:1 (WCAG AA); `ASSIST-03`, every control is read out with its name, role and state ("Show password, button, not pressed"). The numbers are proposals until the author agrees.
- **The password limit (D17):** a new row in the limits table, 0.3b: `LIM-18`, a password is at most 128 characters, a safety limit like the others, enforced by the server and shown in the UI (the form's checklist). ACC-32 keeps its minimum and points to it.
- **How each is tested,** in [architecture 6](../../spec/architecture.md#6-testing-map): a Playwright test measures every tappable element on every screen; a unit test reads the colour pairs in `theme.css`; ARIA-snapshot checks assert name, role and state; the author's two-minute TalkBack pass stays part of acceptance.
- **Backups (D1):** architecture 5 and the M4a scope line say "30 daily snapshots, nothing older"; open point 6 in milestones.md is struck through with the decision; a decisions-log row.
- **ACC-43 (D17):** reworded, for the author to accept: a person's personal data is removed at once from the app and its database, and copies in the backups are gone within 30 days of that, because they keep only 30 days. The old wording could be read as 30 days to delete plus 30 more for the backups, which is 60. It also says what a dish the person added shows afterwards: "a former member" where their name was (the `person` row goes, so the same wording serves someone who left or was removed). The dish's own `added by` is a label like D13's, built in M5a.
- The chapters list says what chapter 8 now holds, and M1a's "Designs missing" note in milestones.md says the screens are built without designs (D4). Its Try it 1 says the invite link is copied from Mailpit on the laptop to the phone (D14), not opened from Mailpit on the phone, and its sentence about ADR 5 names 5, 6 and 10 as the ADR index does.
- **Added from the push review** (the author, 2026-12-07): SEC-03 says how passwords and invite tokens differ from other text (D15), and architecture 4 says that `create-family` skips an existing family only with `--if-none`.

**Done when:** the author has agreed with the three rules, LIM-18, the ACC-43 wording and the backup change. No tests: documents only.

### 2. Chapter 8: the terms text (ACC-22)

Documents only. **The author writes the text** (D2); the agent adds it as section 8.3, opening with a version line (the date) and wrapped in `terms:start` and `terms:end` comments so a test can find it, and links ACC-22 to it.

What the spec already promises, so the text doesn't contradict it:
- **Who can see what:** everyone in a family sees all of its dishes, plans and lists, and the names and email addresses of its people; nobody outside it sees anything (DOM-10).
- **Who the app is for:** invite only, no public sign-up; every child has their own account (spec 2.10).
- **Email:** six kinds only, all plain text (spec 2.8).
- **Leaving and deleting:** a removed person keeps their account (ACC-51); deleting an account removes the person's data at once from the app and its database (ACC-43, D17), and copies in the backups are gone within 30 days (D1); the dishes they added stay in the family's recipe box and show "a former member" where their name was.

**Done when:** the author's text is in chapter 8 and the author has agreed to it.

### 3. EF Core 11

Build only (D5).
- `Microsoft.EntityFrameworkCore` and its `.Relational` and `.Design`, `Npgsql.EntityFrameworkCore.PostgreSQL` and `EFCore.NamingConventions`, all to 11.0.0 in one change; the comment above them in `Directory.Packages.props` changes. Lock files are regenerated and must restore in locked mode on Linux (the check M0 task 2 found it needed).
- **The ADR's condition:** the whole suite passes, and `dotnet ef migrations add` on the new versions gives an empty migration, shown once by hand in the pull request. A permanent test keeps it true.
- ADR 13 gets a dated note: now on EF Core 11, and why. Dependabot's pull request #8 is then moot; whether to close it is the author's call.
- [Architecture 2](../../spec/architecture.md#2-data-and-identity) stops saying that EF Core stays on 10.x, in the same pull request.

**Tests (integration):** `Model_has_no_changes_the_migrations_miss` (`Database.HasPendingModelChanges()` is false). The existing naming-convention test must still pass, including its record of the history table's columns.
**Done when:** CI is green, including the Docker image and the end-to-end tests, and the empty migration has been seen.

### 4. Accounts, families, people and invites: tables and keys

The first real tables, in `MealPlanner.Data`.
- `account`: an Identity user (`IdentityUserContext<Account, Guid>`, so no role tables), with the terms version it accepted and when. **It has a unique index on its normalised email,** so the database, not a check made first, settles two families inviting one address at the same moment (DOM-01). Ids are UUID v7 (`Guid.CreateVersion7()`), made by the server ([architecture 2](../../spec/architecture.md#2-data-and-identity)).
- `family`: name (LIM-08), time zone, and `change_counter`, the family's running counter ([sync contract §1](../../spec/sync-contract.md#1-change-counter)). As a record it also has its own `counter` and `updated_by`, which change only when its settings change. `person` (D6): family, account (unique, so DOM-01 is the database's rule), display name, owner flag with the partial unique index, and `counter` and `updated_by`, which M2a's people list needs. `invite`: family, email, token hash, `invited_by` (empty for the owner's first invite), owner-invite flag, expires, used, cancelled, `counter` and `updated_by`.
- **`tombstone (family_id, entity, id, counter)`,** keyed on its first three columns, with an index on `(family_id, counter)` for M2a's pull. Task 5 only writes to it; the columns and this table are made here so task 5 needs no migration of its own.
- **`updated_by` and `invited_by` have no foreign key (D13).** The write path sets them, so a request can't.
- **ADR 10 (keys):** every family table has `(family_id, id)` as a unique key and every link between family tables uses it, so Postgres refuses a row that links across families; the two labels of D13 are the only person ids that aren't links. Each table's link to `family` cascades on delete, so deleting a family (task 12) can't leave a table behind.
- The migration, in snake_case, with indexes for the queries the tasks after this one use (invites by token hash, open invites by family). Its generated SQL is read in the pull request.
- DOM-02 has a gap by design: between `create-family` and the owner accepting, the family has no owner row. DOM-02 holds from acceptance on.

**Tests (integration):** `DOM_01_database_refuses_a_second_person_for_one_account`; `DOM_01_database_refuses_a_second_account_with_the_same_email_in_any_letter_case`; `DOM_02_database_refuses_a_second_owner_in_one_family`; `Every_family_table_has_a_family_id_and_id_key_and_links_to_family_through_it` (found from the model, so a later table is checked without being listed); `Removing_a_person_neither_fails_nor_changes_the_family_of_rows_that_name_them` (a deleted person's id stays in `updated_by` and `invited_by`, and those rows keep their `family_id`); the tables and columns are snake_case; deleting a family removes its rows (the full check is task 12's). The check that the database refuses a link across families runs in task 5, on test tables that have a real link between them.
**Done when:** the tests pass and the author has read the generated SQL.

### 5. The write path and family isolation

"Built once" ([milestones](../../spec/milestones.md#m1a-join-and-sign-in)): every handler from here on writes through it.
- **One entry point for writes.** It opens a transaction, locks the family row (`SELECT … FOR UPDATE`, written with an interpolated `FromSql` or `ExecuteSql`, which turns the id into a parameter), bumps the family's counter once, and stamps every row it writes with that counter and with `updated_by`: the signed-in person's id, or empty when a `mealplanner` command or a job writes, because nobody is signed in (D13). Deleting a row writes a tombstone `(family_id, entity, id, counter)` with the same counter. The columns and the tombstone table exist from task 4. The `*Raw` methods stay banned.
- **Reads go through a global query filter on the current family.** The family is set from the session (task 9) or, in a `mealplanner` command, explicitly. With no family set, the filter **throws**; it never falls back to no filter ([architecture 2](../../spec/architecture.md#2-data-and-identity)).
- **ADR 5** (change feed under a row lock) and **ADR 6** (isolation through a query filter) are written here, as the [ADR index](../adr/README.md) lists them for M1a.
- A test entity inside the integration tests, never in the app, stands in for the later tables.

**Tests (integration):** `DOM_10_read_of_another_familys_row_through_the_filter_finds_nothing`; `DOM_10_filter_throws_when_no_family_is_set`; `DOM_10_write_cannot_set_another_familys_id`; `DOM_10_link_to_another_familys_row_is_refused_by_the_database`; `Write_bumps_the_counter_once_and_stamps_every_row_with_it`; `Write_that_fails_leaves_the_counter_unchanged`; `Deleting_a_row_writes_a_tombstone_with_the_writes_counter`; `Write_by_a_person_stamps_their_id_and_write_by_a_command_leaves_updated_by_empty`; `Parallel_writes_to_one_family_get_distinct_counters_and_never_deadlock` (the full SYNC-32 test is M2a's).
**Done when:** the tests pass and ADRs 5 and 6 are written for the author to accept.

### 6. Request rules and the abuse harness

- **`MealPlanner.Contracts`** (D12): limit constants (LIM-08, LIM-11, LIM-12, LIM-17) and the request and response records. It has no dependencies. **The first commit proves the idea before anything is built on it:** a request record with validation attributes in `Contracts`, mapped in the server, is validated by it. It is (checked 2026-12-09), so the request records live in `Contracts`, next to the limits and the validation attributes. The UI project references it when its first screen needs a limit.
- **Validation (SEC-01):** `AddValidation()` with attributes on each request record, refusing the whole request with a reason per field ("Name: up to 80 characters") and saving nothing. **One place applies SEC-03** (trim, NFC, invisible control characters removed, length counted as a person sees it, `StringInfo.LengthInTextElements`) to every text a request carries, so no handler can forget it. **Passwords and invite tokens are exempt** (D15): they are a separate `Secret` type that is never trimmed or stripped, because that would silently change a password or break a token. A password is put into NFC and has LIM-18 (at most 128 Unicode code points), and is refused over it **before any hashing**; a token is used as sent and must have the shape of one. No M1a request carries a number or a date from the client (the time zone is a string), so SEC-07 shows as wrong types being refused.
- **The abuse harness (SEC-10):** it finds the endpoints through `EndpointDataSource`, so a new endpoint is found without anyone listing it. Each endpoint registers its cases or declares that it takes no input; an endpoint with neither fails the suite. The standard cases are the spec's list: 100,000 characters, SQL and script snippets, emoji and right-to-left text, control characters, negative and huge numbers, wrong types, unknown fields, another family's ids, oversized bodies. Each must be refused or stored harmlessly, with no 500. Signed-in cases use a helper that task 9 adds.

**Tests (integration):** `SEC_10_an_endpoint_without_abuse_cases_fails_the_suite` (shown with a test-only endpoint added by the test factory); `SEC_01_request_with_an_invalid_field_is_refused_whole_with_a_reason_per_field`; `SEC_03_text_is_trimmed_normalised_and_stripped_of_control_characters`; `SEC_03_length_counts_emoji_and_accented_letters_as_one_character`; `SEC_03_a_secret_field_is_not_trimmed_or_stripped` (leading and trailing spaces and control characters kept); `SEC_03_a_password_arrives_the_same_whether_its_accents_are_composed_or_not`; `LIM_18_a_password_is_limited_to_128_unicode_code_points` (128 single-code-point emoji pass, 129 are refused, and so is one letter with 200 accent marks); `A_secret_that_is_not_the_shape_of_a_token_is_refused_before_hashing`; `SEC_04_sql_snippet_in_a_text_field_is_stored_as_text_or_refused_on_every_endpoint` and `SEC_07_a_number_or_date_in_place_of_text_is_refused_by_every_endpoint` (the harness's cases for those two ids, run against every endpoint it finds). `/api/ping` is the first endpoint the harness covers.
**Done when:** the tests pass and the harness is shown to fail on an endpoint with no cases.

### 7. Email and the public base URL

- `IEmailSender` and a plain-text `EmailMessage`; a MailKit SMTP implementation (D11) configured by settings, so Gmail in M4a changes settings and no code. The AppHost points the server at Mailpit.
- **`PublicBaseUrl`** (D9): the only source of links in emails. In the AppHost's `published` mode it takes the tunnel's URL from a setting beside `AppHost:TunnelId`; in the normal mode it defaults to the server's own address.
- **The invite email:** plain text only. It names the family and who sent it, gives the link `{PublicBaseUrl}/join#<token>` (D8) and says it works for 7 days ([spec 2.8](../../spec/spec.md#28-emails-the-app-sends) wants every email to say who triggered it). The owner's first invite has no sending person, so it says the family "was set up on this server by its administrator". The wording is shown to the author in the pull request.
- **Mailpit stays on the laptop (D14).** Nothing in the AppHost, the README or the tunnel setup exposes it. For the phone, the author copies the link from Mailpit. A text-only email can't carry HTML; M1b adds the test with a person's name that contains HTML.

**Tests (integration):** `Email_links_use_the_public_base_url_not_the_request_host`; `Smtp_sender_delivers_a_plain_text_message_to_mailpit` (one real Mailpit container, its image tag pinned in one shared constant like Postgres's); everything else uses a fake sender.
**Done when:** the tests pass, and a message sent from a test run is seen in the Mailpit inbox.

### 8. Invites and `create-family`

- **The invite service** in `Domain/`: issues a token (32 random bytes, only its SHA-256 stored), valid for 7 days from `TimeProvider` (ACC-21), refuses past 10 open invites (LIM-12) or 12 people (LIM-11). Used by the command now and the owner's endpoints in task 11.
- **`mealplanner create-family --name <name> --owner <email> --time-zone <IANA id>`** (ACC-10): validates the name (LIM-08), the email (LIM-17) and the zone (DOM-24: an IANA id only, so a Windows name such as "Central Standard Time" is refused even where the platform would resolve it); refuses an email that already has an account (ACC-11); writes the family and the owner's invite through the write path; then sends the email (D10) and prints what it did. A failed send is reported with a non-zero exit code and the invite stays. No API path creates a family.
- The command is a slice under `Features/Families/CreateFamily/`; `ServerCommands` learns the new name and its usage text.
- How the command reaches the database and Mailpit on a developer's machine (open point 1, decided by the author on 2026-12-10): the AppHost gives the development Postgres and Mailpit's SMTP fixed host ports, and the README gives the lines that set the settings in a shell. The end-to-end tests keep any free port, so they run beside a developer's app.

**Tests (unit):** the command line: the three options are required, an unknown option is refused with the usage. **(integration):** `ACC_10_create_family_makes_the_family_and_emails_the_owner_an_invite`; `ACC_10_create_family_makes_a_second_family_when_one_already_exists` (it does not skip: `--if-none` is M4a's); `ACC_10_no_api_path_creates_a_family`; `ACC_11_create_family_refuses_an_email_that_already_has_an_account`; `DOM_24_only_iana_zone_ids_are_stored_and_windows_names_and_unknown_zones_are_refused` (`Europe/Warsaw` is stored as given; `Central Standard Time` and `Mars/Olympus` are refused); `LIM_08_family_name_over_80_characters_is_refused`; `LIM_12_eleventh_open_invite_is_refused`; `ACC_21_invite_is_valid_for_7_days_and_not_longer`.
**Done when:** the tests pass and Try it 1's first half works from a shell: the invite arrives in Mailpit.

### 9. The session: sign in, sign out, who am I

- **Cookie sign-in per [ADR 2](../adr/0002-one-origin-cookie-auth.md):** HttpOnly, `Secure`, `SameSite=Lax`, 30 days. **ACC-35 needs more than the default sliding expiry.** The handler renews a cookie only after half its life has gone, so a visit on day 10 would leave it to expire on day 30, twenty days later. The session check renews on every request, so ACC-35 stays literally true (D17, the author, 2026-12-04). **Known cost:** a `Set-Cookie` header of a few hundred bytes on every authenticated response, M2a's 20-second polls included; nothing caches those responses. It is revisited only if a measurement shows a problem.
- **The session is checked on every request, in one query:** account, person and family are read together, and the security stamp is compared in the same lookup, so a password reset or a removal takes effect on the next request, not after Identity's 30-minute re-check ([milestones](../../spec/milestones.md#m1a-join-and-sign-in)). A stale stamp gives 401 and clears the cookie. An account with no person is signed in with no family: every endpoint but `/api/me` and sign-out answers 403 "You're not in a family yet" (ACC-54). The family and the owner flag come from this lookup, never from the cookie or the request (SEC-06).
- **Endpoints** (`Features/Session/…`, D7): `POST /api/session` (email and password; any failure gets one message, "Email or password is wrong", so M1b's lockout needs no change of wording), `DELETE /api/session`, `GET /api/me` (the person, the family's name and time zone, whether they are the owner; or no family; or 401), and `GET /api/antiforgery` (below). Identity's built-in password checks are switched off here, and task 10 adds the app's own for ACC-32.
- **Antiforgery** on every unsafe method of `/api` ([ADR 2](../adr/0002-one-origin-cookie-auth.md)): the client fetches a token from `GET /api/antiforgery` (a safe method that sets the antiforgery cookie and returns the request token; the abuse harness covers it) and sends it in a header; a filter on the `/api` group checks it. There is no exception until M2a's sync endpoint.
- `FakeTimeProvider` joins the test projects (D11); the sign-in helper for the abuse harness and the integration tests lands here.

**Tests (integration):** `ACC_30_sign_in_with_the_right_password_gives_a_session`; `ACC_30_wrong_password_and_unknown_email_get_the_same_answer`; `SEC_03_a_password_with_a_trailing_space_signs_in_only_with_the_space`; `SEC_03_a_password_with_an_accent_signs_in_whether_composed_or_not`; `LIM_18_sign_in_with_a_password_over_128_characters_is_refused_without_hashing` (a counting hasher sees no call); `ACC_35_the_cookie_is_renewed_on_every_request` (a request on day 1 and another on day 2 each set a new expiry 30 days out); `ACC_35_session_lasts_30_days_from_the_last_contact_not_from_sign_in` (day 0 sign in, day 10 contact, day 35 still signed in, then 31 quiet days sign out); `ACC_35_cookie_is_httponly_secure_and_samesite_lax`; `Session_check_reads_stamp_person_and_family_in_one_query` (counts the SQL commands); `Changed_security_stamp_signs_the_person_out_on_the_next_request`; `ACC_54_account_without_a_person_reaches_nothing_but_me_and_sign_out`; `Unsafe_request_without_an_antiforgery_token_is_refused`; `SEC_06_family_comes_from_the_session_not_the_request`. The endpoints' abuse cases.
**Done when:** the tests pass.

### 10. Accepting an invite

- **`POST /api/invites/lookup`** takes the token and returns the family's name and the invited email, or one answer for every kind of unusable invite (unknown, expired, used, cancelled), so nothing is revealed about which. **`POST /api/invites/accept`** takes the token, a name, a password and the terms version, and under the family lock: checks the invite is open (ACC-20, ACC-21) and the family has room (LIM-11), creates the account with its email confirmed (opening the link counts as verifying it, ACC-22) and the person (the owner, for the owner's invite), marks the invite used, records the terms version and time, and signs the person in.
- **The email can't be changed** (ACC-22): the body has no email field, and an extra one is refused as unknown.
- **ACC-32 is checked by the app's own `IPasswordValidator`** (8 characters, a digit, an upper-case and a lower-case letter). It counts code points and accepts letters and digits of any alphabet (`System.Text.Rune`), where Identity's `RequiredLength` counts UTF-16 units and its letter and digit checks see only ASCII. The rules are one method, which puts the password into NFC before it counts or checks, and which the client's checklist (task 14) uses too, so the screen and the server can't disagree; open point 2 decides which project holds it.
- **The terms version must be the current one** (D16), or the answer is a 409 asking the person to reload, so nobody accepts text they didn't see. `TermsVersion.Current` is added to `Contracts` here, with the value from the version line of spec 8.3, so this task starts after task 2.
- **An invite for an address that already has an account is refused with a plain message** until M1b adds ACC-23 (accepting by signing in). **The unique email index from task 4 decides it,** not a check made first: two families may invite one address, and if both invites are accepted at the same moment, one accept creates the account and the other gets this message. The family lock can't settle that, because it belongs to one family.

**Tests (integration):** `ACC_22_accepting_creates_the_account_and_person_and_signs_the_person_in`; `ACC_22_the_email_comes_from_the_invite_and_a_different_one_is_refused`; `ACC_22_terms_version_and_time_are_recorded`; `ACC_22_an_old_terms_version_is_refused`; `Terms_version_constant_equals_the_spec_version_line` (reads `spec/spec.md`); `DOM_01_two_families_inviting_one_address_at_once_make_only_one_account` (two invites, two families, two accepts in parallel: one account, one plain refusal); `SEC_04_a_name_with_sql_in_it_is_stored_as_text_and_other_rows_survive`; `ACC_20_a_used_invite_cannot_be_used_again` and `ACC_20_two_accepts_at_once_let_one_win`; `ACC_21_an_expired_invite_is_refused` (7 days and a second); `DOM_02_the_owner_invite_makes_the_first_person_the_owner`; `ACC_32_password_missing_a_digit_an_upper_or_a_lower_case_letter_or_short_is_refused_naming_the_rule`; `ACC_32_the_minimum_of_8_is_counted_in_code_points` (7 code points that take 8 UTF-16 units are refused); `ACC_32_capitals_and_small_letters_outside_a_to_z_count`; `LIM_18_password_over_128_characters_is_refused_before_hashing`; `LIM_11_thirteenth_person_is_refused`; `SEC_01_name_over_80_characters_is_refused`. The endpoints' abuse cases.
**Done when:** the tests pass, and the "Joining by email invite" scenario passes at the server level.

### 11. Managing the family: the owner's invite endpoints

- **`GET /api/family`:** everyone in the family, with the owner marked, and the open invites (ACC-50: everyone can see them). `POST /api/invites` (the email, LIM-17), `POST /api/invites/{id}/resend` (a new token and a new 7 days, so the old link stops working) and `DELETE /api/invites/{id}` (cancel): owner only (ACC-02).
- **The `OwnerOnly` policy** reads the owner flag from the per-request lookup in task 9, so a hand-over in M12 takes effect at once. **The reflection test** finds every endpoint that carries it and proves a non-owner gets 403; a test-only endpoint shows it finds new ones.
- Another family's invite id gets 404, as if it didn't exist (SEC-06).
- **What inviting an address does, case by case:**
  - **A person already in this family:** refused, "Maria is already in your family" (the owner can see the people anyway).
  - **An address with an open invite:** refused with a message that points to Resend (open point 5).
  - **An address that has an account somewhere else, or an account with no family:** the invite is made and sent, and the answer is the same as for a new address, so the owner can't use the form to find out who has an account. Accepting it is refused until M1b's ACC-23 lets that person sign in to accept; M1b changes this case.

**Tests (integration):** `ACC_04_every_owner_only_endpoint_refuses_a_non_owner_with_403` (by reflection); `ACC_04_the_reflection_test_finds_a_new_owner_only_endpoint`; `ACC_02_only_the_owner_can_invite_resend_or_cancel`; `ACC_02_a_cancelled_invite_link_stops_working`; `ACC_02_a_resent_invite_gets_a_new_link_and_the_old_one_stops`; `ACC_02_inviting_a_person_already_in_the_family_is_refused`; `ACC_02_inviting_an_address_with_an_account_elsewhere_gets_the_same_answer_as_a_new_address`; `ACC_50_everyone_sees_the_people_and_open_invites_and_the_owner_is_marked`; `DOM_10_another_familys_invite_id_gets_404`; `ACC_01_a_person_who_is_not_the_owner_can_read_the_family`. The endpoints' abuse cases.
**Done when:** the tests pass, and the "Only the owner can invite" scenario passes at the server level.

### 12. `seed-demo` and deleting a whole family

- **Deleting a family, the core:** `DELETE FROM family` and the cascades from task 4 do the work, under the family lock; for the seed, the accounts that belonged only to that family go too (open point 4). Its own check finds every table with a `family_id` column through `information_schema` and asserts none still holds a row, so a table added later is checked without anyone listing it. The screen and the owner's confirmation are M12.
- **`mealplanner seed-demo`:** makes a demo family with the Rivera cast through the same services as the real flows, `--reset` deletes it and makes it again, and `--remove` only deletes it. **It refuses to run in Production,** and an unset environment counts as Production, because it creates accounts whose passwords are known and ships in the server's image. Its accounts use addresses that can't collide with a Rivera made by `create-family` (open point 3). The password is long and random (24 characters or more, meeting ACC-32), printed at the end of each run and never committed, which also keeps gitleaks quiet; a fixed password would need an allowlist, which the author must agree to first. Long and random matters because sign-in has no lockout until M1b (open point 7).
- **Isolation through every write path** (milestones): the commands `create-family`, `seed-demo` and the delete each get a test that they can't read, write or link another family's rows.

**Tests (integration):** `DOM_10_deleting_a_family_leaves_no_row_with_its_id_in_any_table`; `DOM_10_deleting_a_family_leaves_the_other_family_untouched`; `DOM_10_seed_demo_does_not_touch_an_existing_family`; `DOM_10_create_family_cannot_link_to_another_familys_rows`; `seed_demo_refuses_to_run_in_production_and_creates_nothing` (and with no environment set); `seed_demo_reset_leaves_one_demo_family`; `DOM_10_a_rivera_person_sees_nothing_of_the_demo_family_in_any_endpoint`.
**Done when:** the tests pass and `seed-demo`, `--reset` and `--remove` work from a shell. Try it 5's other half, what the Rivera accounts can see of the demo family, is proven by the last test above and done by hand in task 16.

### 13. The client: signed-in state, sign in and not in a family

- **Auth state from `GET /api/me`.** Not signed in: the sign-in screen. Signed in with a family: the tabs. Signed in with no family: one screen, "You're not in a family yet. Ask someone in your family to invite you." with Sign out, and no tab bar (ACC-54).
- **Sign in** (ACC-30): email, password and a "Show" button that says its state. Wrong answers show the one message from task 9. **Offline,** every account screen says "You're offline. This needs a connection" ([SYNC-03](../../spec/spec.md#12-what-works-offline)). Sign out is a row on the Family tab, above About.
- **M0's end-to-end tests have to sign in.** Several assume that an anonymous visitor reaches Week: `INST_04_start_url_opens_the_week`, the offline reload in `INST_04_service_worker_caches_the_app`, axe on the four tabs and About, and `UPD_06_about_is_reached_from_the_family_tab`. The fixture grows a "signed in as" helper: it creates a family with the `create-family` code path and joins it through the API. The offline reload is different: with no phone copy of the data until M2a, the app can't know offline who is signed in, so it shows the sign-in screen with the offline message. That test changes to expect it, which still proves the cached app opens (open point 6).
- **The accessibility tests from task 1 arrive here,** running over every screen, M0's included: `ASSIST_01_every_tappable_element_on_the_screen_is_at_least_48px_square`, `ASSIST_02_theme_colour_pairs_meet_the_contrast_ratios` (a unit test over `theme.css`), and ARIA-snapshot checks for `ASSIST_03_controls_say_name_role_and_state`. M0's screens are fixed where they fail.

**Tests (bUnit):** the sign-in form (labels, "Show" toggles the field and its state, an error is tied to the form), the offline message, the not-in-a-family screen. **(Playwright, 360 px and desktop):** sign in and out, signed-out visitors land on sign in, axe on the new screens.
**Screens to accept:** sign in, not in a family. No visual baselines until accepted (D4).
**Done when:** the author has seen both screens on the phone, with a TalkBack pass.

### 14. The client: accept an invite

- **`/join`** reads the token from the fragment (D8), asks `lookup`, and shows the family's name, the email as read-only text, a name, a password with "Show", the live checklist of the four rules of ACC-32 plus the limit of LIM-18 ("at most 128 characters"), counted as the server counts (SEC-03), and a strength bar (drawn plainly because there's no design), and the terms with an "I agree" box (ACC-22). Saving posts to `accept` and lands on Week.
- **The terms text** is a component of the UI project. A test compares it with the text between the `terms:start` and `terms:end` comments in the spec, so the two can't drift apart. This task can't be finished before task 2.
- **The token leaves the address bar** (D8): once the page has read it, a small script file (inline script is banned) calls `history.replaceState`, so the link's token isn't left on screen or in that history entry.
- An unusable invite shows one message and a way to sign in.

**Tests (bUnit):** `ACC_32_checklist_and_strength_bar_update_as_the_person_types`; `LIM_18_checklist_shows_the_limit_and_flags_a_password_over_it`; `ACC_22_terms_shown_are_the_text_in_the_spec`; `ACC_22_the_form_cannot_be_sent_without_agreeing`. **(Playwright):** accept an invite read from Mailpit's inbox, at both sizes; `The_invite_token_is_gone_from_the_address_bar_once_the_page_has_loaded`; `SEC_03_the_checklist_treats_a_composed_and_a_decomposed_accent_the_same` (in the browser, which shows that NFC works in WebAssembly); axe; the accessibility tests of task 13 over the new screen.
**Screens to accept:** accept invite (D4).
**Done when:** the author has seen it on the phone with the terms text in place.

### 15. The client: Manage family

- The Family tab gets its row, **Manage family**, above About, opening `/family/manage`: everyone, with the owner marked; open invites as "Invite sent" with Resend and Cancel; an **Invite by email** button with a small form (ACC-02, ACC-50). A person who isn't the owner sees the list and none of the buttons; hiding is only for tidiness, the server decides (ACC-04). The button disables at 12 people or 10 open invites, with a short hint (the limits' rule).
- **Built so the switch to the local copy is small** (milestones): the screen reads through one small interface, so M2a replaces its source and not the screen.
- Offline, the screen says "You're offline. This needs a connection".

**Tests (bUnit):** an owner sees the buttons and a non-owner doesn't; the limits' hints. **(Playwright):** Resend and Cancel change the list; axe; the accessibility tests over the new screen.
**Screens to accept:** Manage family, the list and invites (D4).
**Done when:** the author has seen it on the phone.

### 16. The two scenarios, and the acceptance pass

- **Playwright tests named after the two scenarios,** at 360 px and desktop, with Mailpit's inbox read through its API and two browser contexts for two people: `Joining_by_email_invite` and `Only_the_owner_can_invite`. They are the only place the whole path runs against the published Production build.
- **Try it 1 on the phone** works by copying the invite link from Mailpit on the laptop to the phone (D14); the README says so, and nothing opens Mailpit through the tunnel.
- README: how to run `create-family` and `seed-demo` locally (open point 1), what the Status section says now, and the new Try it commands. The plan's Acceptance is walked through.
- Housekeeping found on the way is listed in the pull request, not folded in.

**Done when:** [Acceptance](#acceptance) holds.

## Acceptance

1. **Automated:** every test named above passes and CI is green, including axe, the abuse suite, the owner-only reflection test and the two scenarios at 360 px and desktop.
2. **Screens:** sign in, not in a family, accept invite and Manage family (the list and invites) are accepted on the phone, each with a two-minute TalkBack pass, and their baselines are recorded.
3. **By hand:** [Try it](../../spec/milestones.md#m1a-join-and-sign-in) 1 to 5 on the laptop and the A54, including the invite link copied from Mailpit on the laptop and opened on the phone through the tunnel (D14).
4. **Seed data:** `seed-demo` makes the Rivera cast and resets in seconds. Dishes and a planned week come with the milestones that add them.

How `main` is tagged when M1a is accepted is the author's to say (open point 9). The real time M1a took is written next to its M in the [overview](../../spec/milestones.md#overview), as milestones.md asks for M0's, because sixteen pull requests is a lot for an M and the sizes are meant to be corrected from real time.

## Open points for the author

Each has a recommendation. The number says which task needs the answer first.

1. ~~**How the admin commands reach the developer's database and Mailpit (before task 8).** By default Aspire picks the host ports of Postgres and Mailpit and passes the connection settings to the projects it starts, not to a shell. Try it 1 runs `mealplanner create-family` by hand. *Recommended:* fix the host ports of the development Postgres and of Mailpit's SMTP in the AppHost, and have the README give the lines that set the settings in a shell; the password is the dev-only one already in the repo. Settings in the shell, not in a JSON file, keep [check F6](../review/push-review.md#part-1-fixed-checks) quiet: a connection string with a password in a JSON file would need your agreement for an exception. *Other way:* an AppHost resource started on demand from the dashboard, with the settings inherited, which takes more Aspire code and has to ask for the family's name and email somehow.~~ Decided by the author on 2026-12-10: the recommended way.
2. ~~**A `MealPlanner.Contracts` project (before task 6).** The server and the client must share limits and request types, and nothing now lets them. *Recommended:* a new, dependency-free project referenced by the server, the client and the UI, added to architecture 1. *Other way:* the UI project holds them and the server reaches them through the client, which puts server rules inside a component library. Task 6's first commit also checks that the validation generator works across assemblies; if it doesn't, only the limit constants live in `Contracts`.~~ Decided by the author on 2026-12-09: the recommended way. The generator does find records from `Contracts` (D12).
3. **The demo family and the Rivera family (before task 12).** Try it 1 makes Rivera with `create-family`, and Try it 5 makes a second family with `seed-demo`, so the seed can't also use the Rivera addresses. *Recommended:* the seed builds the same cast with addresses like `maria+demo@example.com`, in a family named "Demo". Also: a printed password, as task 12 says, or a fixed one with a gitleaks allowlist.
4. **Do the accounts of a deleted family's people go with it? (task 12, and M12 later).** For the seed, yes. For M12's "Delete the whole family" ([ACC-44](../../spec/spec.md#26-your-own-account)) the spec says the people go, and says nothing of their accounts, which would be left holding an email address and a name. *Recommended:* the core takes a flag, the seed sets it, and M12 decides what its screen offers.
5. **An invite for an address that already has an open invite (before task 11).** The spec doesn't say. *Recommended:* refuse, and point to Resend.
6. **Offline, the app opens on the sign-in screen (task 13).** Until the local copy arrives in M2a, the app can't know offline who is signed in. M0's offline-reload test changes to expect the sign-in screen with the offline message. *Other way:* keep the last answer of `/api/me` in the browser's storage so the shell still opens, which stores a person's name and the family's name on the device and has to be wiped on sign out (SYNC-53). *Recommended:* leave it for M2a.
7. **Sign-in has no lockout or rate limit until M1b.** ACC-31 and the limits are M1b's. The tunnel is anonymous, so while the `published` profile runs, anyone with its address can try passwords on the accounts made for Try it. *Recommended:* leave the scope as it is, run the tunnel only while you try things, and use only Try it accounts and the seed's long random password. **Not Identity's built-in lockout:** it would lock real accounts and never an unknown address, so the lockout message would show which addresses have accounts, which is the leak ACC-31 forbids. No lockout is better than that. *If you want protection sooner:* a limiter per address that counts attempts on the text typed, whether or not an account exists, and answers the same way for both. That is M1b's design started early.
8. ~~**ADRs 6 and 10 as well as 5.**~~ Corrected in task 1: the sentence in milestones.md that named only ADR 5 follows the ADR index. The plan writes 10 in task 4, and 5 and 6 in task 5.
9. **The tag for M1a.** M0 was tagged `v0.1.0` on acceptance. Should M1a be `v0.2.0`, or is the numbering yours to set later?
10. ~~**A longest password.**~~ Decided by the author on 2026-12-04: 128 characters, as LIM-18 in [0.3b](../../spec/spec.md#03b-limits) (D17).
11. ~~**The prefix of the accessibility ids.**~~ Decided by the author on 2026-12-04: `ASSIST-` (D3).
