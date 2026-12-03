# HoopLog

HoopLog is a web app for logging basketball training. Players record their training sessions and drill results. Coaches create teams, build a drill library for each team, and follow how their players are doing. Administrators manage who else is an administrator and see an overview of all teams.

## Concept

A basketball player trains on their own and with a team. HoopLog keeps both in one place:

- A **training session** belongs to one player: the date, how long it lasted, where, and private notes.
- A **drill** belongs to one team. Its coach decides how it is measured: makes out of attempts (free throws), a count (reps), or a duration (seconds).
- A **drill result** connects the two: a player logs, inside one of their sessions, how they did on one of their team's drills.
- The coach sees the results of the team's current players for the team's drills, but never the players' notes, locations or other sessions.

## Features

**Everyone**
- Register with a display name, email and password; log in and out. The display name, not the email, is shown in the menu and on team rosters.
- After 5 wrong passwords the account is locked for 5 minutes.
- Friendly error pages for 400, 404 and 500 responses.

**Players** (every logged-in user)
- Join a team with its 8-character join code. One person can be a Player in one team and the Coach of another.
- Log, edit and delete training sessions. The list is newest first, 10 per page, with a search in location and notes and a date range filter.
- Add, edit and delete drill results inside a session, for the active drills of the teams they belong to.

**Coaches** (the user who creates a team)
- Create teams and share the join code. **Rotate code** makes a new code, and the old one stops working.
- Remove members from the roster.
- Manage the team drill library: add, edit and archive drills, with a search in name and description and 10 drills per page. The metric type cannot be changed once results exist.
- **Player progress**: the drill results of the team's current players, 10 per page.

**Administrators** (`/Administration`)
- **Users**: search all accounts by name or email (10 per page) and use **Make administrator** or **Remove administrator**. An administrator cannot remove their own role, and the last administrator cannot be removed.
- **Teams**: a read-only overview of all teams with their coach and player counts (10 per page). Join codes are not shown.

## Technologies

- ASP.NET Core 8 MVC (.NET 8)
- Entity Framework Core 8.0.31 with SQL Server or LocalDB
- ASP.NET Core Identity 8.0.31 (own `AccountController`, no Identity UI)
- Bootstrap 5.1, jQuery 3.6, jQuery Validation 1.19.5 with the unobtrusive adapter 4.0
- DotNetEnv 3.2.0 (optional `.env` file for configuration)
- Tests: xUnit 2.5.3, EF Core SQLite 8.0.31 (in-memory database), coverlet 6.0.0 (code coverage)

## Architecture

The code is split into three projects with one job each, plus a test project:

```
Browser
   │   requests with the login cookie and antiforgery tokens
   ▼
HoopLog.Web        controllers, Razor views, input and view models, the Coach policy, Program.cs
   │   calls service interfaces (ITeamService, IDrillService, ...)
   ▼
HoopLog.Services   business rules, owner-scoped queries, paging and search, seeding
   │   LINQ queries through EF Core
   ▼
HoopLog.Data       HoopLogDbContext, entities, enums, migrations
   │
   ▼
SQL Server

tests/HoopLog.Tests  ──►  HoopLog.Services and HoopLog.Data, on an in-memory SQLite database
```

- **HoopLog.Web** handles HTTP only: it reads the current user's ID, validates the input model, calls a service and chooses a view or a redirect. It references `HoopLog.Data` for the entity and enum types, for Identity, and for the `Coach` policy handler, which reads team memberships.
- **HoopLog.Services** holds all the rules about who may see or change what. It knows nothing about HTTP, so the tests call it directly.
- **HoopLog.Data** describes the database: tables, keys, relations, maximum lengths and check constraints.

Services are registered in `Program.cs` with `AddScoped`, so each request gets its own instances and its own `HoopLogDbContext`.

### Project structure

| Folder | Contents |
|---|---|
| `src/HoopLog.Web/Controllers` | MVC controllers: Account, Home, Teams, Drills, Sessions |
| `src/HoopLog.Web/Areas/Administration` | The Administration area: Dashboard, Users and Teams controllers inherit `AdministrationController`, which requires the `Administrator` role |
| `src/HoopLog.Web/Authorization` | The `Coach` policy requirement and its handler |
| `src/HoopLog.Web/ViewModels` | Input models with validation attributes, view models, and small display helpers (`DrillResultFormatter`, `EnumDisplayExtensions`) |
| `src/HoopLog.Web/Views` | Razor views, the shared layout and partial views (pagination, validation scripts) |
| `src/HoopLog.Web/wwwroot` | CSS, JavaScript, and the Bootstrap and jQuery libraries |
| `src/HoopLog.Services` | Service interfaces and their implementations |
| `src/HoopLog.Services/Models` | Query models (search, filter and page), `PagedResult<T>`, and the models the services return |
| `src/HoopLog.Services/Seeding` | `IdentitySeeder`, `DemoDataSeeder` and their options |
| `src/HoopLog.Data` | `HoopLogDbContext` |
| `src/HoopLog.Data/Models` | Entities (User, Team, TeamMembership, Drill, TrainingSession, DrillResult), role names and enums |
| `src/HoopLog.Data/Migrations` | EF Core migrations |
| `tests/HoopLog.Tests` | xUnit tests for the services, the seeders, the query model and the database constraints |

### Services

| Service | Used by | Responsibility |
|---|---|---|
| `IAccountService` | `AccountController` | Creates an account and gives it the `User` role in one transaction |
| `ITeamService` | `TeamsController`, `DemoDataSeeder` | Create and join teams, roster, join code rotation, removing members, coach check, player progress |
| `IDrillService` | `DrillsController`, `SessionsController`, `DemoDataSeeder` | Drill library of coached teams (search, paging, create, edit, archive) and the drills a player may log |
| `ISessionService` | `SessionsController`, `DemoDataSeeder` | The user's own sessions (search, date filter, paging) and their drill results |
| `IAdminUserService` | Administration `UsersController` | User list with search and paging; add or remove the Administrator role |
| `IAdminTeamService` | Administration `TeamsController` | Read-only team overview with paging |
| `IdentitySeeder` | `Program.cs` at startup | Creates the roles and the configured administrator account |
| `DemoDataSeeder` | `Program.cs` at startup | Adds a demo team, accounts, drills and sessions to an empty database |

### Data model

- **User** (Identity user with a `DisplayName`) owns many **TrainingSessions**.
- **Team** has a unique 8-character `JoinCode` and many **TeamMemberships**. A membership links one user to one team with the role `Coach` or `Player`; a user can be in a team only once.
- **Drill** belongs to one team and has a `Category`, a `MetricType` and an `IsArchived` flag.
- **DrillResult** belongs to one session and one drill. It stores `Makes`/`Attempts` or a `Value`, depending on the drill's metric type.
- Deleting a session deletes its results (cascade). A drill that has results cannot be deleted (restrict), which is one reason drills are archived instead.

## Design decisions

- **Three projects instead of one.** The controllers stay thin, and the rules live in services that can be tested without a web server or SQL Server.
- **Team roles in the database, site roles in Identity.** "Coach" only makes sense for one team, so it is a column on `TeamMembership` and is checked on every request. `User` and `Administrator` are site-wide, so they are Identity roles.
- **Archive instead of delete.** Old results keep pointing at their drill, so a player's history and the coach's progress view stay complete.
- **Metric type is locked once results exist.** Changing "makes/attempts" to "duration" would make old results meaningless. The service returns `DrillUpdateResult.MetricTypeLocked` and the form shows why.
- **404 for both missing and forbidden.** Every service query filters by the current user, so someone else's record looks exactly like one that does not exist. The app never confirms that another user's data exists.
- **Transactions where two writes belong together.** Registration creates the account and adds the `User` role in one transaction, so there is never an account without a role. Demo seeding is also all or nothing, so a failed start can simply be retried.
- **Demo data goes through the real services.** `DemoDataSeeder` creates teams, drills, sessions and results with the same services the controllers use, so demo data obeys the same rules as user data.
- **SQLite in-memory for tests instead of the EF Core InMemory provider.** SQLite is a real relational database: it enforces foreign keys, unique indexes and check constraints and runs real transactions, so the tests catch the same errors SQL Server would.
- **Check constraints mirror the validation.** If validation is ever skipped (a bug, a manual insert), the database still refuses impossible numbers.
- **Stable paging.** A page number outside the range is clamped to the first or last page instead of showing an empty list. Every paged list is sorted down to a unique column (the ID; for users, the email, which Identity keeps unique), so rows with equal names never swap places between pages.
- **Search that ignores upper and lower case.** The drill and user searches upper-case both the text and the column, so they ignore case on SQL Server and on SQLite. The session search uses the database's comparison, which ignores case with SQL Server's default collation.
- **Configuration outside the code.** The connection string and seed passwords come from `appsettings.json`, environment variables or an untracked `.env` file, never from C# code.

## Validation

Input is checked in three layers. Each layer stops what the one before it might miss.

### 1. Client side (browser)

The Login, Register, team Create and Join, drill Create and Edit, session Create and Edit, and Edit drill result pages load `_ValidationScriptsPartial`. jQuery Validation reads the `data-val-*` attributes that the input models' data annotations generate, so most mistakes are shown before the form is sent. The add-result form on the session page is checked on the server only. This layer is for convenience only, because a user can switch it off.

### 2. Server side (controllers and services)

Every POST checks `ModelState.IsValid` again, whatever the browser did.

| Form | Rules |
|---|---|
| Register | Display name 2–50 characters; valid email up to 256; password 8–100 characters with a digit, a lower-case and an upper-case letter (Identity); passwords must match; email must be unused |
| Login | Valid email up to 256; password required |
| Team | Name 2–100 characters, not counting spaces at the start or end |
| Join code | Exactly 8 letters or digits |
| Drill | Name up to 100, description up to 1000, a known category and metric type, a team |
| Session | Date required, from 1 Jan 2000 and at most 2 days ahead; duration 1–600 minutes; location up to 200; notes up to 500 |
| Drill result | Attempts 1–10,000; makes 0–10,000 and not more than attempts; value 0–100,000; durations at most 86,400 seconds (24 hours); notes up to 500. The controller checks which fields the drill's metric type needs |
| Search and filters | Search text up to 100 characters; the "from" date cannot be after the "to" date. Invalid query values fall back to the unfiltered list |

The services then check what attributes cannot: the user owns the session, the drill belongs to one of the user's teams and is not archived, the user coaches the team, the join code exists and the user is not already a member, and the metric type is not changed after results exist.

### 3. Database

- Required columns and maximum lengths matching the input models.
- Unique indexes: `Team.JoinCode` and (`TeamId`, `UserId`) on memberships.
- Foreign keys with cascade or restrict delete rules.
- Check constraints: `DurationMinutes > 0`, `Makes >= 0`, `Attempts >= 0`, `Makes <= Attempts` and `Value >= 0`.

## Security measures

- **Login required by default.** A global `AuthorizeFilter` protects every action. Only Register, Login, Access denied and the error pages allow anonymous visitors; every other page, including the home page, sends them to the login page.
- **Owner-scoped queries.** Sessions and results are always loaded with the owner's ID in the query; team data is loaded through the user's membership. A record that is missing or belongs to someone else returns 404.
- **Authorization policies.** The Drills pages need the `Coach` policy, and the Administration area needs the `Administrator` role.
- **CSRF protection.** All 15 POST actions have `[ValidateAntiForgeryToken]`, and every form sends the token.
- **No open redirects.** After login the return URL is used only if `Url.IsLocalUrl` accepts it.
- **Passwords and accounts.** Identity hashes passwords and enforces the password rules, unique emails and lockout after 5 failed logins.
- **Cookies.** The login cookie is `HttpOnly`, sent only over HTTPS (`SecurePolicy.Always`), `SameSite=Lax`, and expires after 14 days without activity.
- **Role changes apply at once.** The security stamp is checked on every request, so a removed administrator loses access on their next request.
- **No injection paths.** All database access goes through EF Core LINQ (parameterized SQL); there is no raw SQL. Razor encodes all output, and the views do not use `Html.Raw`.
- **Unguessable join codes.** Codes are generated with `RandomNumberGenerator`, and a coach can rotate a code that leaked.
- **No secrets in code.** Connection strings and passwords come from configuration. `.env` is ignored by git. The only password in the repository is the clearly labelled demo password in `appsettings.json` (see below).
- **Careful logging.** Logs record user IDs, not emails or passwords. The one exception is the startup message that names the seeded administrator email.
- **HTTPS and errors.** Outside Development the app uses HSTS and a generic error page that hides exception details. `UseHttpsRedirection` sends HTTP requests to HTTPS when the app has an HTTPS address.

## Authorization model

- **Team roles belong to a team.** `TeamMembership.Role` is `Coach` or `Player` for one specific team. Team permissions are read from the database on every request, so removing a member takes effect right away.
- **Site-wide roles come from ASP.NET Core Identity.** Every account has the `User` role, and administrators also have `Administrator`. The Administration link is shown only to administrators; other users who open the area are sent to the Access denied page, and anonymous visitors to the login page.
- **Administrators manage the Administrator role** on the Users page. An administrator cannot remove their own Administrator role, and the last administrator cannot be removed. Removing the role keeps the account's `User` role.
- **Drills can be logged only by members of the drill's team and managed only by its coach.** The Drills link is shown only to coaches; other users who open the page are sent to the Access denied page.
- **The progress page shows only the team's current players**, and only drill, date, result and player name.

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server LocalDB, which is installed with Visual Studio's "ASP.NET and web development" workload, or any SQL Server instance

The EF Core command-line tool does not need a global install: the repository pins `dotnet-ef` 8.0.31 in `dotnet-tools.json`, and setup step 3 installs it.

## Setup

No configuration is needed. The default connection string in `src/HoopLog.Web/appsettings.json` uses LocalDB (`(localdb)\MSSQLLocalDB`, database `HoopLog`).

The commands below name the project folder they work on, because the .NET 8 SDK cannot read the `HoopLog.slnx` solution file (newer SDKs can).

1. Clone the repository:

   ```
   git clone https://github.com/Ra4i/HoopLog.git
   ```

2. Go into the repository folder. Run all the commands below from here:

   ```
   cd HoopLog
   ```

3. Install the pinned EF Core command-line tool (`dotnet-ef` 8.0.31) for this repository:

   ```
   dotnet tool restore
   ```

4. Build the web app. This also builds `HoopLog.Services` and `HoopLog.Data` and restores the NuGet packages, which `dotnet ef` needs on a fresh clone:

   ```
   dotnet build src/HoopLog.Web
   ```

5. Create the database:

   ```
   dotnet ef database update --project src/HoopLog.Data --startup-project src/HoopLog.Web
   ```

   `--project` points to `HoopLog.Data`, which holds the `DbContext` and the migrations. `--startup-project` points to the web app, which holds the configuration with the connection string. The app also applies any pending migrations when it starts, so this step mainly lets you see migration errors before the first run.

6. Start the app:

   ```
   dotnet run --project src/HoopLog.Web
   ```

   This uses the `http` launch profile. Open **http://localhost:5161** in your browser.

   In Visual Studio, open `HoopLog.slnx`, right-click the **HoopLog** project, choose **Set as Startup Project**, and press **F5**. To use HTTPS instead, run `dotnet run --project src/HoopLog.Web --launch-profile https` and open **https://localhost:7190**. If the browser warns about the certificate, run `dotnet dev-certs https --trust` once.

## Configuration (optional)

To use a different SQL Server, copy `.env.example` to `.env` in the repository root (the folder that contains `HoopLog.slnx`) and set `ConnectionStrings__DefaultConnection`. `.env.example` starts with the same LocalDB value as `appsettings.json`; replace it with your own, for example:

```
ConnectionStrings__DefaultConnection=Server=YOUR_SERVER;Database=HoopLog;User Id=YOUR_USER;Password=YOUR_PASSWORD;TrustServerCertificate=True
```

At startup the app looks for `.env` in the current folder and then in each parent folder, so the file in the repository root is found whether the app starts from the root or from `src/HoopLog.Web`. Its values are loaded as environment variables, and environment variables override `appsettings.json`. Each line must be `NAME=value` (blank lines and `#` comments are allowed); a line in any other form stops the app at startup with a syntax error. `.env` is listed in `.gitignore`, so it is never committed. Run the `dotnet ef database update` command from setup step 5 again after changing the connection string.

## Seeded accounts and demo data

When the app starts, it applies any pending migrations, creates the `User` and `Administrator` roles if they are missing, and creates an administrator account. If the database has no teams yet, it also adds demo data: a coach, three players, the team **HoopLog Demo Team**, two drills of each metric type, and training sessions with drill results. The first player has more sessions than fit on one page, so paging can be tried right away. The passwords come from the `Seed` section of `src/HoopLog.Web/appsettings.json`:

| Account | Email | Password |
|---|---|---|
| Administrator | `admin@hooplog.local` | `Demo-Admin-123` |
| Coach (Maria Petrova) | `coach@hooplog.local` | `Demo-User-123` |
| Player (Alex Ivanov, 12 sessions) | `player1@hooplog.local` | `Demo-User-123` |
| Player (Nikol Georgieva) | `player2@hooplog.local` | `Demo-User-123` |
| Player (Daniel Dimitrov) | `player3@hooplog.local` | `Demo-User-123` |

These are **demo credentials for local use only**. To use your own, set `Seed__AdminEmail`, `Seed__AdminPassword` and `Seed__DemoPassword` in `.env`; never run the app on a public server with the demo values. If the administrator email or password is empty, no administrator account is created. If `DemoPassword` is empty, no demo data is added. Accounts are created only once: changing a password in configuration later does not change the password of an existing account.

## Getting started

The quickest tour uses the seeded accounts: log in as `player1@hooplog.local` to see sessions with paging, as `coach@hooplog.local` to see the drill library and **Player progress**, and as `admin@hooplog.local` for the Administration area.

To try everything from scratch:

1. Click **Register** and create an account.
2. Go to **Teams**, then **Create team**. You become the team's coach, and the team page shows its join code.
3. A **Drills** link now appears in the menu. Click **Add team drill**, choose your team, and pick a metric type.
4. In a private window or another browser, register a second account. Go to **Teams**, then **Join with code**, and enter the code.
5. As the second account, go to **Sessions**, then **Add session**, and fill in the date and duration. Open the session with its 👁️ (**View details**) button and use the **Add drill result** form to log a result for your team's drill.
6. Back as the coach, go to **Teams**, click **Open** next to the team, then click **Player progress** to see the result.

## Tests

The tests are in `tests/HoopLog.Tests` (xUnit). They run the services against an in-memory SQLite database, so they need no SQL Server and no `.env` file. Run them from the repository root:

```
dotnet test tests/HoopLog.Tests
```

There are 189 tests:

| Test class | Tests | What it covers |
|---|---|---|
| `DrillServiceTests` | 36 | Drills a player may log, coach-only drill management, archived drills hidden, metric type lock, search, paging and page clamping |
| `SessionServiceTests` | 31 | Owner scoping for every read and write, result rules (archived drill, other team, other user), search, date filter including both end days, paging |
| `TeamServiceTests` | 29 | Create (trimmed name, code, creator as coach), join cases, roster, join code visible only to the coach, code rotation, removing members, progress and its paging |
| `AdminUserServiceTests` | 26 | User search and paging, promote, demote, cannot demote yourself or the last administrator |
| `SessionQueryModelTests` | 15 | Validation of the session search and date filter |
| `DemoDataSeederTests` | 14 | Demo data content, runs only on an empty database, all or nothing on failure |
| `IdentitySeederTests` | 13 | Roles, administrator from configuration, running twice adds nothing, invalid or missing values |
| `CheckConstraintTests` | 12 | Each database check constraint rejects bad rows and accepts valid ones |
| `AdminTeamServiceTests` | 8 | Team overview member counts, sorting and paging |
| `AccountServiceTests` | 4 | Registration gives only the `User` role; taken email, rejected password, missing role keeps nothing |
| `TestDatabaseTests` | 1 | The test database helpers save rows that a new database context can read back |

### Test coverage

Measured on 3 December 2026 for the `HoopLog.Services` project:

| Metric | Covered | Coverage |
|---|---|---|
| Lines | 653 of 676 | **96.59%** |
| Branches | 129 of 138 | **93.47%** |

To measure it yourself:

```
dotnet test tests/HoopLog.Tests --collect:"XPlat Code Coverage" --settings tests/HoopLog.Tests/coverlet.runsettings
```

The coverlet collector writes a `coverage.cobertura.xml` file into a new folder under `tests/HoopLog.Tests/TestResults/`, which is ignored by git. The `line-rate` and `branch-rate` of the `HoopLog.Services` package in that file are the line and branch coverage. The settings file limits the measurement to `HoopLog.Services`, because the generated EF Core migrations in `HoopLog.Data` would otherwise hide the real number. Controllers and views are not unit tested; they were checked by hand in the browser.

## Known limitations

- No email confirmation, password reset or account settings page.
- A team has exactly one coach (its creator). There is no way to add a second coach or transfer the team.
- Players cannot leave a team themselves; the coach removes them. Teams cannot be deleted.
- Archived drills cannot be restored.
- Login shows the same message for an unknown email and a wrong password, but the response time can differ slightly. This is accepted because registration already shows whether an email is taken.
