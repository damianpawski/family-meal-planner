# Family meal planner

One shared place for a family to keep its recipes, plan the week's breakfasts, lunches and dinners, and get a shopping list from the plan, which works start to finish in a shop with no signal. It's a phone-first progressive web app for one family, built with .NET 11: Blazor WebAssembly in the browser, ASP.NET Core and PostgreSQL on the server.

The project is spec-driven. Requirements have ids (`SYNC-15`, `SEC-02`), the tests that prove them are named after those ids as the code arrives, and significant decisions are recorded as ADRs.

## Status

Planning is done, and the first milestone, M0 (a walking skeleton that installs on a phone), is under way. Its progress, task by task, is in [the M0 plan](docs/plan/M0.md#progress); the [milestones overview](spec/milestones.md#overview) shows what comes after it.

## Documents

| Document | What it says |
|---|---|
| [spec/intent.md](spec/intent.md) | Why the app exists and what success looks like |
| [spec/spec.md](spec/spec.md) | What the app does, as numbered requirements with Given/When/Then scenarios |
| [spec/architecture.md](spec/architecture.md) | How it's built |
| [spec/sync-contract.md](spec/sync-contract.md) | How phones and the server stay in step, offline included |
| [spec/milestones.md](spec/milestones.md) | The order it's built in, M0 to M13 |
| [docs/plan/](docs/plan/) | The plan for the current milestone, task by task |
| [docs/adr/](docs/adr/README.md) | Architecture decision records |
| [docs/conventions.md](docs/conventions.md) | How code, tests, commits and pull requests are written |
| [docs/review/push-review.md](docs/review/push-review.md) | The review every push passes before it's published |
| [CLAUDE.md](CLAUDE.md) | Working rules for the coding agents that build the app |

## Working on it

**Prerequisites**
- The .NET SDK version in [global.json](global.json), exactly (it's pinned, with no roll-forward).
- PowerShell 7.4 or later, [gitleaks](https://github.com/gitleaks/gitleaks), and [Claude Code](https://claude.com/claude-code), signed in. The pre-push review needs all three.
- Docker Desktop, running, for the local Postgres and Mailpit containers and for the integration tests.
- The development HTTPS certificate, trusted: `dotnet dev-certs https --trust`.

**Once per clone**
1. Switch on the pre-push review: `git config core.hooksPath .githooks`.
2. Create `.git/info/personal-strings`, the private list the review checks every push against ([check F3](docs/review/push-review.md#part-1-fixed-checks)). It stays inside `.git`, so it's never committed.

**Running the app**
1. `dotnet run --project src/MealPlanner.AppHost`. The first run also downloads the Aspire CLI that matches the AppHost (through `dnx`, from nuget.org) and the Postgres and Mailpit images, so it takes a few minutes.
2. Open the dashboard link the console prints; it carries a login token. `postgres`, `mailpit` and `server` show as running, and `migrate` as finished: it brings the database up to date, and the server only starts once it has.
3. Open the app from the `server` row's link, <https://localhost:7180>. Mailpit's inbox is linked from its row, and catches every email the app sends.

Stop it with Ctrl+C. The database is kept in a Docker volume between runs (`mealplanner.apphost-…-postgres-data`); deleting the volume starts again from an empty database.

**Creating a family.** A family is made only by a command, which emails its owner an invite (ACC-10). With the app running, give a second PowerShell window the settings the AppHost would give the server, then run it:

```powershell
$env:ConnectionStrings__mealplanner = 'Host=localhost;Port=54320;Database=mealplanner;Username=postgres;Password=local-dev-only'
$env:Email__Host = 'localhost'
$env:Email__Port = '11025'
$env:Email__Security = 'None'
$env:Email__From = 'mealplanner@example.com'
$env:PublicBaseUrl = 'https://localhost:7180'  # the tunnel's URL, to open the invite on the phone
dotnet run --project src/MealPlanner.Server --no-launch-profile --no-build -- create-family --name Rivera --owner maria@example.com --time-zone Europe/Warsaw
```

The invite arrives in Mailpit's inbox. Its link can't be accepted yet: that page comes later in M1a.

**On the phone** ([D7](docs/plan/M0.md#decisions)). The phone gets a published build in Production, never the development server, through a named [Dev Tunnel](https://learn.microsoft.com/azure/developer/dev-tunnels/) whose URL stays the same, because an installed app is tied to its URL.
1. Once: install the CLI (`winget install Microsoft.devtunnel`), sign in with `devtunnel user login`, then create the tunnel with anonymous access, pointed at the published server's port:
   ```
   devtunnel create mealplanner --allow-anonymous
   devtunnel port create mealplanner -p 5190
   ```
   `devtunnel show mealplanner` prints its URL.
2. Tell the AppHost that URL, in the shell you run it from, so that links in emails open on the phone: `$env:AppHost__TunnelUrl = '<the tunnel's URL>'` in PowerShell. It stays out of the repository, because anyone who has it can reach the app while the tunnel runs. Mailpit is never put behind the tunnel: open its inbox on the laptop and copy a link from there to the phone. Then `dotnet run --project src/MealPlanner.AppHost --launch-profile published`. The dashboard shows `publish` and `migrate` finish, then `server` (the published build, on <http://localhost:5190>) and `tunnel` running.
3. On the phone, open the tunnel's URL in Chrome. Dev Tunnels shows a warning page on the first visit; tap **Continue**. Then tap ⋮ › **Install app**. A home-screen shortcut ("Add to home screen" that only makes a shortcut) opens with the address bar, so choose Install.
4. Open the app from its icon: full screen. After an AppHost restart it opens again at the same URL.

An unused tunnel expires after 30 days without activity, and with it the phone's icon stops working. `devtunnel list` shows whether it still exists; a tunnel created again most likely gets a new URL, and the app has to be installed again.

**Tests:** `dotnet test` runs the unit, component, integration and end-to-end tests. The integration tests start their own Postgres container, so Docker Desktop must be running. The end-to-end tests also publish the server and drive it in Chromium (downloaded on the first run), which takes about a minute; `dotnet test --project tests/MealPlanner.E2ETests` runs only them.

The pre-push review's own code has [Pester](https://pester.dev) tests. Install the version CI uses once, with `Install-Module Pester -RequiredVersion 6.2.0 -Scope CurrentUser -SkipPublisherCheck` (Windows comes with Pester 3.4, signed by a different publisher, which is why the install needs the last switch), then run `Invoke-Pester tests/PushReview`.

**CI** ([.github/workflows/ci.yml](.github/workflows/ci.yml)) runs on every pull request and on `main`: a locked restore, the licence check against [ADR 12](docs/adr/0012-licence-and-supply-chain.md)'s lists, the build, every test, the push review's fixed checks on the pull request's commits, and the Pester tests. The licence check runs locally the same way, after a restore: `./.github/scripts/check-licences.ps1`. Dependabot proposes package, action and SDK updates ([.github/dependabot.yml](.github/dependabot.yml)).

**Commits and pull requests** follow [docs/conventions.md](docs/conventions.md): one logical change per commit, a message that says why, `Spec:` and `Task:` trailers, one pull request per plan task, and rebase-and-merge only. Before anything is pushed, the pre-push hook runs fixed checks and a four-pass AI review; CI repeats the fixed checks on every pull request.

## Licence

The code and documents are licensed under the [MIT Licence](LICENSE).
