# HoopLog

HoopLog is a web app for logging basketball training. Players record their training sessions and drill results. Coaches create teams, build a drill library for each team, and follow how their players are doing.

## Features

- **Accounts:** register with a name, email and password, then log in and out. Your name is shown in the menu and on team rosters instead of your email. After 5 wrong passwords the account is locked for 5 minutes.
- **Teams with join codes:** create a team and share its 8-character code. Others join with the code. A coach can generate a new code with **Rotate code** (the old code stops working) and remove members.
- **Per-team roles:** the user who creates a team is its Coach, and everyone who joins is a Player. One person can be a Coach in one team and a Player in another.
- **Team drill library:** coaches add and edit drills for the teams they coach. Each drill has a category and a metric type. The metric type cannot be changed once results exist. Drills are archived instead of deleted, so old results stay visible.
- **Sessions and drill results:** log a session (date, duration, location, notes), then add results for your teams' drills. Results are recorded as makes/attempts, a count (reps) or a duration (seconds). Sessions and results can be edited and deleted.
- **Coach progress view:** a coach sees the drill results of the team's current players: drill, date, result and the player's name. Notes and locations stay private.

## Technologies

- ASP.NET Core 8 MVC (.NET 8)
- Entity Framework Core 8.0.31 with SQL Server / LocalDB
- ASP.NET Core Identity 8.0.31 (custom `AccountController`, no Identity UI)
- Bootstrap 5.1
- jQuery 3.6 and jQuery Validation 1.19.5 with the unobtrusive adapter 4.0
- DotNetEnv 3.2.0 (optional `.env` file for configuration)

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server LocalDB, which is installed with Visual Studio's "ASP.NET and web development" workload, or any SQL Server instance

The EF Core command-line tool does not need a global install: the repository pins `dotnet-ef` 8.0.31 in `dotnet-tools.json`, and setup step 3 installs it.

## Setup

No configuration is needed. The default connection string in `src/HoopLog.Web/appsettings.json` uses LocalDB (`(localdb)\MSSQLLocalDB`, database `HoopLog`).

The code is split into three projects under `src/` (`HoopLog.Web`, `HoopLog.Services`, `HoopLog.Data`) and a test project under `tests/`. The commands below name the project folder they work on, because the .NET 8 SDK cannot read the `HoopLog.slnx` solution file (newer SDKs can).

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

   `--project` points to `HoopLog.Data`, which holds the `DbContext` and the migrations. `--startup-project` points to the web app, which holds the configuration with the connection string.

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

At startup the app looks for `.env` in the current folder and then in each parent folder, so the file in the repository root is found whether the app starts from the root or from `src/HoopLog.Web`. Its values are loaded as environment variables, and environment variables override `appsettings.json`. `.env` is listed in `.gitignore`, so it is never committed. Run the `dotnet ef database update` command from setup step 5 again after changing the connection string.

## Seeded accounts and demo data

When the app starts, it applies any pending migrations, creates the `User` and `Administrator` roles if they are missing, and creates an administrator account. If the database has no teams yet, it also adds demo data: a coach, three players, the team **HoopLog Demo Team**, two drills of each metric type, and training sessions with drill results. The first player has more sessions than fit on one page. The passwords come from the `Seed` section of `src/HoopLog.Web/appsettings.json`:

| Account | Email | Password |
|---|---|---|
| Administrator | `admin@hooplog.local` | `Demo-Admin-123` |
| Coach (Maria Petrova) | `coach@hooplog.local` | `Demo-User-123` |
| Player (Alex Ivanov, 12 sessions) | `player1@hooplog.local` | `Demo-User-123` |
| Player (Nikol Georgieva) | `player2@hooplog.local` | `Demo-User-123` |
| Player (Daniel Dimitrov) | `player3@hooplog.local` | `Demo-User-123` |

These are **demo credentials for local use only**. To use your own, set `Seed__AdminEmail`, `Seed__AdminPassword` and `Seed__DemoPassword` in `.env`; never run the app on a public server with the demo values. If the administrator email or password is empty, no administrator account is created. If `DemoPassword` is empty, no demo data is added. Accounts are created only once: changing a password in configuration later does not change the password of an existing account.

## Tests

The unit tests are in `tests/HoopLog.Tests` (xUnit). They test the services in `HoopLog.Services` against an in-memory SQLite database, so they need no SQL Server and no `.env` file. Run them from the repository root:

```
dotnet test tests/HoopLog.Tests
```

### Test coverage

To measure code coverage of the services:

```
dotnet test tests/HoopLog.Tests --collect:"XPlat Code Coverage" --settings tests/HoopLog.Tests/coverlet.runsettings
```

The coverlet collector writes a `coverage.cobertura.xml` file into a new folder under `tests/HoopLog.Tests/TestResults/`, which is ignored by git. The `line-rate` of the `HoopLog.Services` package in that file is the line coverage. The settings file limits the measurement to `HoopLog.Services`, because the generated EF Core migrations in `HoopLog.Data` would otherwise hide the real number.

## Getting started

1. Click **Register** and create an account.
2. Go to **Teams**, then **Create team**. You become the team's coach, and the team page shows its join code.
3. A **Drills** link now appears in the menu. Click **Add Team Drill**, choose your team, and pick a metric type.
4. In a private window or another browser, register a second account. Go to **Teams**, then **Join with code**, and enter the code.
5. As the second account, go to **Sessions**, then **Add New Session**, and fill in the date and **Duration (minutes)**. Open the session with its 👁️ (**View Details**) button and use **Add Drill Result** to log a result for your team's drill.
6. Back as the coach, go to **Teams**, click **Open** next to the team, then click **Player progress** to see the result.

## Project structure

| Folder | Contents |
|---|---|
| `src/HoopLog.Web/Controllers` | MVC controllers: Account, Home, Teams, Drills, Sessions |
| `src/HoopLog.Web/Areas/Administration` | The Administration area: its controllers inherit `AdministrationController`, which requires the `Administrator` role, and its views |
| `src/HoopLog.Services` | Business logic and data access behind interfaces (`ITeamService`, `IDrillService`, `ISessionService`) |
| `src/HoopLog.Services/Models` | Query and result models that the services take and return (`PagedResult`, `SessionQueryModel`, team details and progress) |
| `src/HoopLog.Data` | The EF Core `HoopLogDbContext` |
| `src/HoopLog.Data/Models` | EF Core entities (User, Team, TeamMembership, Drill, DrillResult, TrainingSession) and enums |
| `src/HoopLog.Web/ViewModels` | Input models with validation attributes, view models for pages, and small display helpers (`DrillResultFormatter`, `EnumDisplayExtensions`) |
| `src/HoopLog.Web/Views` | Razor views, the shared layout and partial views |
| `src/HoopLog.Web/Authorization` | The "Coach" policy requirement and its handler |
| `src/HoopLog.Data/Migrations` | EF Core migrations for the database schema |
| `src/HoopLog.Web/wwwroot` | Static files: CSS, JavaScript, and the Bootstrap and jQuery libraries |
| `tests/HoopLog.Tests` | xUnit unit tests for the services, with an in-memory SQLite test database |

## Authorization model

- **Team roles belong to a team.** `TeamMembership.Role` is `Coach` or `Player` for one specific team. Team permissions are read from the database on every request, so removing a member takes effect right away.
- **Site-wide roles come from ASP.NET Core Identity.** Every account has the `User` role, and administrators also have `Administrator`. Identity stores the roles in the login cookie and reloads them from the database on every request, so a role change applies on the user's next request. The **Administration** area (`/Administration`) needs the `Administrator` role: its link is shown only to administrators, other users who open it are sent to the Access denied page, and anonymous visitors to the login page.
- **Administrators manage the Administrator role** on the **Users** page. An administrator cannot remove their own Administrator role, and the last administrator cannot be demoted. Removing the role keeps the account's `User` role.
- **All data access is scoped inside the service queries.** Sessions and results can only be read or changed by their owner. Drills can be logged only by members of the drill's team and managed only by its coaches. The progress page shows only the team's current players.
- **Missing and forbidden look the same.** If a record does not exist or belongs to someone else, the app returns 404, so it never confirms that another user's data exists.
- The **Drills** page needs the "Coach" policy (you coach at least one team). The **Drills** link is shown only to coaches, and other users who open the page are sent to an Access denied page.

## Known limitations

- No email confirmation, password reset or account settings page.
- A team has exactly one coach (its creator). There is no way to add a second coach or transfer the team.
- Players cannot leave a team themselves; the coach removes them. Teams cannot be deleted.
- Archived drills cannot be restored.
- Login shows the same message for an unknown email and a wrong password, but the response time can differ slightly. This is accepted because registration already shows whether an email is taken.
