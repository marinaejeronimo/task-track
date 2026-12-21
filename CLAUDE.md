# TaskTrack

Personal task manager. Users register, log in with JWT and manage only their own tasks. I (the developer) review every change before it is accepted.

## Acceptance criteria

1. A visitor can register with a unique email and a password of at least 8 characters that is not only spaces. Duplicate emails are rejected with 409 Conflict.
2. A registered user can log in and receives a JWT. Wrong credentials return 401 without revealing which field is wrong.
3. A logged-in user can create a task. Title is required (max 100 characters), description is optional (max 1000), status starts as Todo, and the due date cannot be in the past.
4. A user can list their tasks and see which ones are overdue. The API filters by status; the page shows one column per status and filters by title.
5. A user can edit and delete only their own tasks. Another user's task returns 404.
6. A task can move between statuses (Todo, InProgress, Done), except directly from Todo to Done. Setting the status it already has, or an unknown one, is invalid.
7. Unauthenticated calls to task endpoints return 401. Register, login and health endpoints are public.
8. The app starts with a seeded demo user and sample tasks.

## Architecture (Clean Architecture)

- `src/TaskTrack.Domain`: entities (`TaskItem`, `User`), `TaskItemStatus`, domain rules. No NuGet packages, no references to other projects.
- `src/TaskTrack.Application`: use cases (`TaskService`, `AuthService`), DTOs, input validation, and the interfaces it needs (`ITaskRepository`, `IUserRepository`, `IPasswordHasher`, `ITokenService`). References Domain only.
- `src/TaskTrack.Infrastructure`: implementations of the Application interfaces (ADO.NET repositories, JWT, password hashing, database initializer with schema and seed). References Application.
- `src/TaskTrack.Tasks.Api` and `src/TaskTrack.Identity.Api`: thin controllers and the DI composition root. They map `Result` to HTTP status codes and return errors as `ProblemDetails`.
- `src/TaskTrack.Api.Common`: what both APIs share (error mapping, exception handling, reading the user id from the token, health endpoint, CORS, OpenAPI). References Domain only.
- `frontend/tasktrack-web`: Angular 22 SPA.

Dependencies always point inward. Never reference Infrastructure or ASP.NET Core from Domain or Application.

## Hard constraints

- .NET 10, C#, ASP.NET Core Web API with controllers. SQL Server 2022 running in Docker.
- Do NOT use Entity Framework, Dapper or MediatR (or any other ORM or mediator library).
- Data access is plain ADO.NET with `Microsoft.Data.SqlClient`. Always use parameterized commands; never build SQL with string concatenation or interpolation.
- Use `TimeProvider` for the current time; never call `DateTime.Now` or `DateTime.UtcNow` directly.
- Expected failures (validation, not found, conflict) return a `Result`; exceptions are only for unexpected failures.
- The current user id always comes from the JWT claims, never from the request body or query string.
- A user must never read, change or delete another user's task; such requests return 404.
- Secrets (JWT key, connection string) come from configuration or environment variables, never hard-coded in source.
- No symbolic links anywhere in the repository.

## Design principles (SOLID)

- Single Responsibility: one reason to change per class. Controllers only translate HTTP, services hold use cases, repositories only access data.
- Open/Closed: extend behavior without editing stable code (for example, error-to-status mapping in one extensible place).
- Liskov Substitution: implementations honor their interface contracts; no NotImplementedException.
- Interface Segregation: small, focused interfaces; no consumer depends on methods it does not use.
- Dependency Inversion: depend on abstractions defined in Application; inject dependencies through constructors, never `new` up services.
- Also: favor composition over inheritance, keep methods small, avoid duplication, no premature abstraction.

## Testing and workflow (TDD)

- Follow Red, Green, Refactor. Write the failing test first, show it to me, and wait for my approval before implementing.
- Keep steps small. Stop after each step and summarize what changed.
- Test stack: xUnit, NSubstitute, `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing), Testcontainers for SQL Server, `WebApplicationFactory` for API tests. Do not use FluentAssertions or Moq.
- Test names follow `Method_Scenario_ExpectedResult`.
- Run `dotnet build` and `dotnet test` after every change and report the result. The build must have no warnings.

## Conventions

- Nullable reference types enabled; treat warnings as errors in src projects.
- File-scoped namespaces, one public type per file, `async` methods end with `Async` and accept a `CancellationToken`.
- Commit messages use Conventional Commits (`test:`, `feat:`, `fix:`, `refactor:`, `docs:`, `chore:`).

## Demo data

Seed one demo user `demo@tasktrack.dev` / `Demo@123` with a few sample tasks in different statuses, one of them overdue.
