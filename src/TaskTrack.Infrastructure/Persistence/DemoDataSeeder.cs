using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Persistence;

/// <summary>Adds the demo user, and its sample tasks whenever that user has none.</summary>
internal sealed class DemoDataSeeder(
    IUserRepository users, ITaskRepository tasks, IPasswordHasher passwordHasher, TimeProvider timeProvider)
{
    // Public demo credentials documented in CLAUDE.md, not a secret.
    private const string DemoEmail = "demo@tasktrack.dev";
    private const string DemoName = "Demo User";
    private const string DemoPassword = "Demo@123";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var demoUser = await users.GetByEmailAsync(DemoEmail, cancellationToken)
            ?? await AddDemoUserAsync(cancellationToken);

        var existingTasks = await tasks.ListAsync(demoUser.Id, null, cancellationToken);
        if (existingTasks.Count > 0)
        {
            return;
        }

        foreach (var task in CreateSampleTasks(demoUser.Id))
        {
            await tasks.AddAsync(task, cancellationToken);
        }
    }

    private async Task<User> AddDemoUserAsync(CancellationToken cancellationToken)
    {
        var demoUser = User.Create(DemoEmail, DemoName, passwordHasher.Hash(DemoPassword)).Value;
        var saved = await users.AddAsync(demoUser, cancellationToken);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException($"Could not seed the demo user: {saved.Error.Code}.");
        }

        return demoUser;
    }

    // Restore instead of Create, because an overdue task cannot be created as a new one.
    private TaskItem[] CreateSampleTasks(Guid userId)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        return
        [
            TaskItem.Restore(
                Guid.NewGuid(), userId, "Pay the electricity bill", "Overdue sample task.",
                today.AddDays(-3), TaskItemStatus.Todo),
            TaskItem.Restore(
                Guid.NewGuid(), userId, "Prepare the project presentation", "Slides and a short demo.",
                today.AddDays(2), TaskItemStatus.InProgress),
            TaskItem.Restore(
                Guid.NewGuid(), userId, "Book a dentist appointment", null,
                today.AddDays(7), TaskItemStatus.Todo),
            TaskItem.Restore(
                Guid.NewGuid(), userId, "Set up the development environment", "Docker, .NET SDK and SQL Server.",
                null, TaskItemStatus.Done),
        ];
    }
}
