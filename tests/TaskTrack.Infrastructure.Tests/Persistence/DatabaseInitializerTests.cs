using Microsoft.Data.SqlClient;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Tests.Persistence;

[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class DatabaseInitializerTests(SqlServerFixture fixture)
{
    private const string DemoEmail = "demo@tasktrack.dev";

    [Fact]
    public async Task InitializeAsync_EmptyServer_SeedsDemoUserWithWorkingPassword()
    {
        var demo = await fixture.CreateRepository().GetByEmailAsync(DemoEmail, CancellationToken.None);

        Assert.NotNull(demo);
        Assert.True(fixture.PasswordHasher.Verify("Demo@123", demo.PasswordHash));
    }

    [Fact]
    public async Task InitializeAsync_AlreadyInitialized_KeepsExistingDemoUser()
    {
        var repository = fixture.CreateRepository();
        var before = await repository.GetByEmailAsync(DemoEmail, CancellationToken.None);

        await fixture.CreateInitializer().InitializeAsync(CancellationToken.None);

        var after = await repository.GetByEmailAsync(DemoEmail, CancellationToken.None);
        Assert.NotNull(before);
        Assert.Equal(before.Id, after?.Id);
        Assert.Equal(before.PasswordHash, after?.PasswordHash);
    }

    [Fact]
    public async Task InitializeAsync_EmptyServer_CreatesIndexOnTaskUserId()
    {
        const string sql =
            """
            SELECT COUNT(*)
            FROM sys.indexes AS i
            JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
            WHERE i.object_id = OBJECT_ID(N'dbo.Tasks')
                AND ic.key_ordinal = 1
                AND COL_NAME(ic.object_id, ic.column_id) = N'UserId';
            """;
        await using var connection = fixture.ConnectionFactory.Create();
        await using var command = new SqlCommand(sql, connection);
        await connection.OpenAsync();

        Assert.Equal(1, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task InitializeAsync_EmptyServer_SeedsSampleTasksInEveryStatusWithOneOverdue()
    {
        var tasks = await ListDemoTasksAsync();

        Assert.Equal(Enum.GetValues<TaskItemStatus>(), tasks.Select(task => task.Status).Distinct().Order());
        Assert.Single(tasks, task => task.IsOverdue(fixture.TimeProvider));
        Assert.Distinct(tasks.Select(task => task.Title));
    }

    [Fact]
    public async Task InitializeAsync_AlreadyInitialized_KeepsExistingSampleTasks()
    {
        var before = await ListDemoTasksAsync();

        await fixture.CreateInitializer().InitializeAsync(CancellationToken.None);

        var after = await ListDemoTasksAsync();
        Assert.NotEmpty(before);
        Assert.Equal(before.Select(task => task.Id), after.Select(task => task.Id));
    }

    // As in a database created before tasks existed.
    [Fact]
    public async Task InitializeAsync_DemoUserWithoutTasks_SeedsSampleTasks()
    {
        var before = await ListDemoTasksAsync();
        foreach (var task in before)
        {
            await fixture.CreateTaskRepository().DeleteAsync(task.Id, task.UserId, CancellationToken.None);
        }

        await fixture.CreateInitializer().InitializeAsync(CancellationToken.None);

        var after = await ListDemoTasksAsync();
        Assert.NotEmpty(after);
        Assert.Equal(before.Select(task => task.Title), after.Select(task => task.Title));
    }

    private async Task<IReadOnlyList<TaskItem>> ListDemoTasksAsync()
    {
        var demo = await fixture.CreateRepository().GetByEmailAsync(DemoEmail, CancellationToken.None);
        Assert.NotNull(demo);

        return await fixture.CreateTaskRepository().ListAsync(demo.Id, null, CancellationToken.None);
    }
}
