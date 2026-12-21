# TaskTrack

A personal task manager. Users register, log in and manage only their own tasks.

- **Backend:** two ASP.NET Core Web APIs on .NET 10, Clean Architecture, plain ADO.NET (no Entity Framework, Dapper or MediatR)
- **Database:** SQL Server 2022 in Docker
- **Frontend:** Angular 22
- **Method:** test-driven development

| Document | What it covers |
|---|---|
| [GENAI.md](GENAI.md) | How AI was used: prompts, output, validation and corrections |
| [CLAUDE.md](CLAUDE.md) | The rules given to the AI assistant |

## User story

> **As a** person with many things to do,<br>
> **I want to** keep all my tasks in one private place and follow their progress,<br>
> **So that** I don't forget anything and always know what to do next.

### Acceptance criteria

**My account**

- I can register with my name, my email and a password of at least 8 characters, and I am logged in right away.
- I can't register an email that is already in use, or a password made only of spaces.
- I can log in with my email and password. If I get one wrong, the message doesn't say which one.
- After too many attempts, I have to wait before I try again.

**My tasks**

- I can create a task with a title. The description and the due date are optional, and the due date can't be in the past.
- I see my tasks in three columns: To do, In progress and Done.
- I can tell which tasks are overdue. A task that is done is never overdue.
- I can filter my tasks by title.
- I can edit a task, and delete it after confirming.
- I can move a task to another status, but not directly from To do to Done: I have to start a task before I finish it.

**My privacy**

- I have to log in to see or change any task.
- Nobody else can see, change or delete my tasks. For them, my tasks don't exist.

## Run it

### What you need

- [.NET SDK 10](https://dotnet.microsoft.com/download) (10.0.404 or later)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/), running
- [Node.js](https://nodejs.org/) 22.22.3+, 24.15+ or 26+

Ports 1433, 4200, 5001 and 5002 must be free.

### Start everything (Windows)

From the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File start.ps1
```

The browser opens at <http://localhost:4200>. Log in with the demo user:

| Email | Password |
|---|---|
| `demo@tasktrack.dev` | `Demo@123` |

[start.ps1](start.ps1) starts the database, both APIs and the page. It also creates a random database password and JWT key on your machine, because neither is in the source code. The first time takes a few minutes, mostly to download SQL Server.

To stop, close the three windows it opened and run `docker compose stop`.

### Manual setup (macOS, Linux or step by step)

<details>
<summary>Show the steps</summary>

Run every command from the repository root.

#### 1. Start the database

Copy the example file, then open `.env` and choose a password. Avoid `;`, quotes and `$`, which have a special meaning in connection strings and in Docker Compose.

```
cp .env.example .env
```

```
docker compose up -d --wait
```

#### 2. Set the two secrets

The connection string and the JWT key are never in the source code. Both APIs read them from the same [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), so you set them only once.

**PowerShell**

```powershell
$password = (Select-String '^MSSQL_SA_PASSWORD=(.+)$' .env).Matches[0].Groups[1].Value
dotnet user-secrets set "ConnectionStrings:TaskTrack" "Server=127.0.0.1,1433;Database=TaskTrack;User Id=sa;Password=$password;TrustServerCertificate=true" --project src/TaskTrack.Identity.Api

$bytes = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes)) --project src/TaskTrack.Identity.Api
```

**Bash**

```bash
password=$(grep '^MSSQL_SA_PASSWORD=' .env | cut -d= -f2-)
dotnet user-secrets set "ConnectionStrings:TaskTrack" "Server=127.0.0.1,1433;Database=TaskTrack;User Id=sa;Password=$password;TrustServerCertificate=true" --project src/TaskTrack.Identity.Api

dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)" --project src/TaskTrack.Identity.Api
```

#### 3. Start both APIs

Each one in its own terminal. The first start creates the database, the tables and the demo data.

```
dotnet run --project src/TaskTrack.Identity.Api
```

```
dotnet run --project src/TaskTrack.Tasks.Api
```

In Visual Studio, use **Configure Startup Projects > Multiple startup projects** and choose both APIs.

#### 4. Start the page

```
cd frontend/tasktrack-web
npm ci
npm start
```

Open <http://localhost:4200> and log in with the demo user.

</details>

### Take a quick tour

1. Open the page without logging in: it goes to the login page.
2. Log in as the demo user: the sample tasks appear in three columns, and one is overdue.
3. Create a task without a title, then with one: a validation message, then the task in "To do".
4. Open its status list: "Done" is unavailable. Move it to "In progress", then to "Done".
5. Edit one task and delete another: deleting asks for confirmation.
6. Make the window narrow: the columns become rows with arrows.
7. Log out and register a new user: the list is empty, because the demo user's tasks are private.

### If something fails

| Problem | Cause |
|---|---|
| An API stops with "Connection string 'TaskTrack' is missing" or "'Jwt' needs an Issuer, an Audience, a Key…" | The secrets are missing. Run `start.ps1`, or step 2 of the manual setup |
| An API stops with "Login failed for user 'sa'" | The password in `.env` changed after the database was created. Put the old one back, or run `docker compose down -v`, which **deletes all data** |
| "Too many attempts" at login | The limit is 10 login and register attempts per minute. Wait and try again |

## Tests

```
dotnet test
```

The integration tests start their own SQL Server in Docker with Testcontainers. To run only the tests that don't need Docker:

```
dotnet test --filter "Category!=Integration"
```

The page:

```
cd frontend/tasktrack-web
npm test -- --watch=false
```

| Tests | What they check |
|---|---|
| `Domain.Tests` | The rules of tasks and users |
| `Application.Tests` | The use cases, with the repositories mocked |
| `Infrastructure.Tests` | The repositories against a real SQL Server, the JWT and password hashing |
| `Api.Common.Tests`, `Identity.Api.Tests`, `Tasks.Api.Tests` | Status codes, authentication and error format, through HTTP |
| `*.spec.ts` | The pages, used as a user would: by labels, buttons and visible text |

## Architecture

```mermaid
flowchart LR
    Web[Angular page] -->|/api/auth| Identity[Identity.Api :5001]
    Web -->|/api/tasks| Tasks[Tasks.Api :5002]
    Identity --> Infrastructure
    Tasks --> Infrastructure
    Identity --> Application
    Tasks --> Application
    Infrastructure --> Application
    Application --> Domain
    Infrastructure --> DB[(SQL Server)]
```

| Project | Responsibility |
|---|---|
| `TaskTrack.Domain` | Entities and business rules. No packages and no references to other projects |
| `TaskTrack.Application` | Use cases, and the interfaces they need. References only Domain |
| `TaskTrack.Infrastructure` | ADO.NET repositories, database creation, JWT, password hashing |
| `TaskTrack.Identity.Api` | Register, login, current user |
| `TaskTrack.Tasks.Api` | Task endpoints |
| `TaskTrack.Api.Common` | What both APIs share: error mapping, exception handling, CORS, OpenAPI |

Dependencies always point inward, so the business rules know nothing about SQL Server or HTTP.

### Decisions worth knowing

- **Expected failures are a `Result`, not an exception.** One class, `ErrorMapper`, decides which HTTP status each kind of error becomes.
- **Another user's task returns 404, not 403.** A 403 would confirm that the task exists. Every query also filters by the owner, whose id comes only from the token.
- **Details and status are saved by separate commands.** Otherwise, editing a title could undo a status change made at the same moment. If the status changed in the meantime, the API returns 409.
- **"Today" is the UTC date**, in the API and on the page, so the rules don't depend on the server's time zone. In Brazil, "today" therefore changes at 9 PM.
- **Two APIs, one database.** They can be deployed separately, but they share a schema. This keeps a small project simple; separate databases would need a way to keep users in sync.

## Endpoints

In Development, each API has interactive documentation at `/scalar`.

**Identity API**, <http://localhost:5001/scalar>

| Method | Path | Token | Answers |
|---|---|---|---|
| POST | `/api/auth/register` | No | 201, 400, 409, 429 |
| POST | `/api/auth/login` | No | 200, 400, 401, 429 |
| GET | `/api/auth/me` | Yes | 200, 401 |
| GET | `/api/health` | No | 200 |

**Tasks API**, <http://localhost:5002/scalar>

| Method | Path | Token | Answers |
|---|---|---|---|
| GET | `/api/tasks?status=InProgress` | Yes | 200, 400, 401 |
| GET | `/api/tasks/{id}` | Yes | 200, 401, 404 |
| POST | `/api/tasks` | Yes | 201, 400, 401 |
| PUT | `/api/tasks/{id}` | Yes | 200, 400, 401, 404 |
| PATCH | `/api/tasks/{id}/status` | Yes | 200, 400, 401, 404, 409 |
| DELETE | `/api/tasks/{id}` | Yes | 204, 401, 404 |
| GET | `/api/health` | No | 200 |

The `status` filter is optional. The statuses are `Todo`, `InProgress` and `Done`. Errors use the standard `ProblemDetails` format.

Scalar has no field for the token yet: add the header `Authorization: Bearer <token>` by hand.

## Known limitations

- **HTTP only.** Fine on `localhost`, but HTTPS is required before publishing.
- **The token is in the browser's `localStorage`**, so a script injection on the page could read it. The page never renders user text as HTML.
- **Logging out doesn't cancel the token on the server.** It stays valid until it expires, up to 60 minutes after login.
- **The demo user is created in every environment.** That should become a setting before publishing.
- **The list has no pagination.**
- **Login fails** if the browser blocks site storage, or if the device clock is more than an hour ahead.
