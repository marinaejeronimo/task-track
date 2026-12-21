# How I used generative AI

I built TaskTrack with **Claude Code**. The AI wrote most of the code. I chose the architecture and the rules, wrote the instructions, reviewed the tests, usually before the implementation, tested the application and decided what to fix.

## 1. The prompts

I didn't ask for the whole application in one prompt. I used three layers:

1. **Permanent rules**, in [CLAUDE.md](CLAUDE.md): acceptance criteria, architecture, forbidden libraries, security rules and the way of working. The AI reads this file in every session.
2. **One prompt per step**, small enough for me to review: domain, use cases, database, API, page.
3. **Review agents**, in [.claude/agents](.claude/agents): one for code quality and one for security. They only report problems; they don't fix them.

The rule that mattered most is this one, from `CLAUDE.md`:

> Write the failing test first, show it to me, and wait for my approval before implementing.

It let me correct the *behavior* while it was still a list of tests, before there was any code to defend.

### The prompt for the task API

This is the prompt I sent for the task endpoints:

```text
Step 8: TaskTrack.Tasks.Api, tests first with WebApplicationFactory.
Endpoints, all [Authorize], user id from the "sub" claim only:
GET /api/tasks?status=, GET /api/tasks/{id}, POST /api/tasks (201 + Location),
PUT /api/tasks/{id}, PATCH /api/tasks/{id}/status, DELETE /api/tasks/{id} (204).
Reuse AddJwtAuthentication, the exception handler and the Result-to-status mapping
(move shared API code to a place both APIs can use without duplicating it).
OpenAPI + Scalar in Development, CORS for http://localhost:4200, port 5002.
Write failing tests for status codes, 401 without a token and 404 for another user's task first.
```

And the one for the rules behind it:

```text
Step 5: TaskItem in the Domain, TDD.
Write failing tests first for:
- TaskItem.Create: valid task starts as Todo; empty or whitespace title fails; title over 100 chars
  fails; description over 1000 chars fails; due date before today fails (today from TimeProvider).
- Status transitions: Todo->InProgress, InProgress->Done, Done->Todo are valid; any other is invalid.
- IsOverdue: true only when due date is before today and status is not Done.
Show me the failing tests, then implement after my approval.
```

Why they are written this way:

- **Exact contracts** (verbs, paths, status codes) leave little to guess, and are easy to check.
- **Security rules are explicit.** "User id from the `sub` claim only" prevents the common mistake of trusting an id sent by the client.
- **The failures are listed**, not only the success. An AI tends to cover the happy path first.
- **There is a stopping point**, so I review small pieces.

## 2. A sample of the output

An endpoint. It only translates HTTP; the rules are in the inner layers:

```csharp
[HttpPatch("{id:guid}/status")]
public async Task<IActionResult> ChangeStatusAsync(
    Guid id, ChangeStatusRequest request, CancellationToken cancellationToken)
{
    var result = await taskService.ChangeStatusAsync(id, User.GetRequiredUserId(), request, cancellationToken);

    return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult();
}
```

The SQL behind it, **after** the correction described below. It filters by the owner, and saves only if the status is still the one that was read:

```sql
UPDATE dbo.Tasks
SET Status = @Status
WHERE Id = @Id AND UserId = @UserId AND Status = @ExpectedStatus;
```

Full code: [TasksController.cs](src/TaskTrack.Tasks.Api/Controllers/TasksController.cs), [TaskService.cs](src/TaskTrack.Application/Tasks/TaskService.cs), [TaskItem.cs](src/TaskTrack.Domain/Entities/TaskItem.cs), [TaskRepository.cs](src/TaskTrack.Infrastructure/Persistence/TaskRepository.cs).

## 3. How I validated it

- **Tests before code.** For most steps I approved the failing tests before any implementation. A test had to fail for the expected reason before the implementation.
- **A real database.** The repository tests run against SQL Server in Docker, because a mock can't show that a query is wrong.
- **Independent reviews.** The review agents started without the reasoning of the session that wrote the code. Their findings were checked against the code before I decided what to fix.
- **Using the application.** I registered, logged in and used the screens myself. This found problems that no test had shown.
- **Automatic checks.** Warnings are errors in the `src` projects, and the packages were checked for known vulnerabilities.

## 4. What was corrected

### Found by the reviews and by running the code

| The AI's code | Why it was wrong | Correction |
|---|---|---|
| Editing a task saved all its fields | A title edit could undo a status change made at the same moment. The AI had told me "last save wins" was acceptable | Details and status are saved separately; a conflict returns 409 |
| `?status=Todo,Done` returned 200 | .NET combined the two names and returned only the `Done` tasks: a wrong answer that looked right | Only one exact name is accepted; anything else is 400 |
| Login had no attempt limit | In a local test, the security agent tried 1,024 wrong passwords in 8.5 seconds | 10 attempts per minute per IP address, then 429 |
| An oversized request returned 500 | It was the client's mistake, but was logged as a server failure | It returns 413 |
| The database was created before the settings were checked | With no JWT key, the API changed the database and only then stopped | The settings are checked first |
| Connection pooling kept the startup lock | The second API to start would have waited until it timed out | That connection is no longer pooled |
| The edit form loaded its task only once | Going from one task to another through the browser history could overwrite the wrong task | The form reloads when the address changes |

### Found by me, using the application

| What I saw | What I decided |
|---|---|
| After dividing the tasks into columns, the status filter made no sense | Replace it with a filter by title |
| The AI misunderstood the layout I wanted for small screens | I sent a sketch, and it was redone |
| A task in progress couldn't go back to "To do" | Allow it, and later block only "To do" directly to "Done" |
| An alert said a task was "changed somewhere else" when it wasn't | The page was hiding the real reason. A refused move now has its own message |

### A correction that caused another bug

The security review found that logging out in one tab left the other tabs logged in. The fix worked, but it had a side effect: **a wrong password in one tab now logged out the others.** The tests passed, because nobody had thought of that case. A second review found it.

The lesson I take from this: code written by an AI to fix a bug needs the same review as the original code.

## 5. Edge cases, authentication and validation

**Authentication**
- An unknown email and a wrong password give the same answer. The API also verifies a fake hash when the email doesn't exist, so the response time doesn't reveal it either.
- Two simultaneous registrations with the same email: the database's unique constraint decides, and the second gets 409.
- A token that is expired, changed, signed with another key or without a valid user id gets 401.

**Authorization**
- Every query filters by the owner. A `userId` sent in the body or in the address is ignored, and there is a test for that.
- Another user's task gives exactly the same answer as one that doesn't exist.

**Validation**
- The limits are tested on both sides: 100 characters pass, 101 fail.
- An overdue task can still be edited, as long as its date isn't moved to another past date.
- The page repeats the validation to help the user, but the API is the one that decides.

## 6. What I would do differently

- **Commit the failing tests separately.** I worked test-first, but most commits contain the tests and the code together, so the history doesn't show it.
- **Settle the status rule earlier.** It changed twice after I used the page. A quick prototype would have shown it sooner.
- **Review each correction**, not only each step.

The known gaps are in the [README](README.md#known-limitations).
