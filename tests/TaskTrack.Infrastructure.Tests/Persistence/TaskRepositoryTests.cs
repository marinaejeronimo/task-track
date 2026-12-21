using System.Data;
using Microsoft.Data.SqlClient;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Persistence;

namespace TaskTrack.Infrastructure.Tests.Persistence;

[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class TaskRepositoryTests(SqlServerFixture fixture)
{
    private static readonly DateOnly DueDate = new(2026, 3, 10);

    private readonly TaskRepository _sut = fixture.CreateTaskRepository();

    [Fact]
    public async Task AddAsync_FullTask_CanBeReadBackById()
    {
        var task = CreateTask(await AddUserAsync(), status: TaskItemStatus.InProgress);

        await _sut.AddAsync(task, CancellationToken.None);

        AssertSameTask(task, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task AddAsync_NoDescriptionAndNoDueDate_CanBeReadBackById()
    {
        var task = TaskItem.Restore(
            Guid.NewGuid(), await AddUserAsync(), "Write report", null, null, TaskItemStatus.Todo);

        await _sut.AddAsync(task, CancellationToken.None);

        AssertSameTask(task, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task AddAsync_LongestValuesWithSqlAndUnicode_AreStoredUnchanged()
    {
        var title = "José'); DROP TABLE dbo.Tasks;-- 日本".PadRight(TaskItem.TitleMaxLength, '本');
        var description = new string('日', TaskItem.DescriptionMaxLength);
        var task = TaskItem.Restore(
            Guid.NewGuid(), await AddUserAsync(), title, description, DueDate, TaskItemStatus.Todo);

        await _sut.AddAsync(task, CancellationToken.None);

        AssertSameTask(task, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        var userId = await AddUserAsync();

        Assert.Null(await _sut.GetByIdAsync(Guid.NewGuid(), userId, CancellationToken.None));
    }

    [Fact]
    public async Task GetByIdAsync_AnotherUsersTask_ReturnsNull()
    {
        var task = await AddTaskAsync(await AddUserAsync());
        var otherUserId = await AddUserAsync();

        Assert.Null(await _sut.GetByIdAsync(task.Id, otherUserId, CancellationToken.None));
    }

    [Fact]
    public async Task ListAsync_NoStatus_ReturnsOnlyTasksOfUserByDueDateWithUndatedLast()
    {
        var userId = await AddUserAsync();
        var undated = TaskItem.Restore(Guid.NewGuid(), userId, "Undated", null, null, TaskItemStatus.Todo);
        await _sut.AddAsync(undated, CancellationToken.None);
        var later = await AddTaskAsync(userId, DueDate.AddDays(1), TaskItemStatus.Done);
        var sooner = await AddTaskAsync(userId, DueDate);
        await AddTaskAsync(await AddUserAsync());

        var tasks = await _sut.ListAsync(userId, null, CancellationToken.None);

        Assert.Equal([sooner.Id, later.Id, undated.Id], tasks.Select(task => task.Id));
    }

    [Theory]
    [InlineData(TaskItemStatus.Todo)]
    [InlineData(TaskItemStatus.InProgress)]
    [InlineData(TaskItemStatus.Done)]
    public async Task ListAsync_WithStatus_ReturnsOnlyTasksOfUserInThatStatus(TaskItemStatus status)
    {
        var userId = await AddUserAsync();
        var otherUserId = await AddUserAsync();
        foreach (var each in Enum.GetValues<TaskItemStatus>())
        {
            await AddTaskAsync(userId, status: each);
            await AddTaskAsync(otherUserId, status: each);
        }

        var tasks = await _sut.ListAsync(userId, status, CancellationToken.None);

        var task = Assert.Single(tasks);
        Assert.Equal(userId, task.UserId);
        Assert.Equal(status, task.Status);
    }

    [Fact]
    public async Task ListAsync_UserWithoutTasks_ReturnsEmptyList()
    {
        Assert.Empty(await _sut.ListAsync(await AddUserAsync(), null, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateDetailsAsync_OwnTask_StoresNewDetailsInThatTaskOnly()
    {
        var userId = await AddUserAsync();
        var task = await AddTaskAsync(userId);
        var untouched = await AddTaskAsync(userId);
        var updated = TaskItem.Restore(
            task.Id, userId, "New title", "New description", DueDate.AddDays(7), task.Status);

        var found = await _sut.UpdateDetailsAsync(updated, CancellationToken.None);

        Assert.True(found);
        AssertSameTask(updated, await _sut.GetByIdAsync(task.Id, userId, CancellationToken.None));
        AssertSameTask(untouched, await _sut.GetByIdAsync(untouched.Id, userId, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateDetailsAsync_NoDescriptionAndNoDueDate_ClearsStoredValues()
    {
        var task = await AddTaskAsync(await AddUserAsync());
        var updated = TaskItem.Restore(task.Id, task.UserId, task.Title, null, null, task.Status);

        await _sut.UpdateDetailsAsync(updated, CancellationToken.None);

        AssertSameTask(updated, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateDetailsAsync_StatusChangedSinceItWasRead_KeepsStoredStatus()
    {
        var stored = await AddTaskAsync(await AddUserAsync(), status: TaskItemStatus.InProgress);
        var readEarlier = TaskItem.Restore(
            stored.Id, stored.UserId, "New title", stored.Description, stored.DueDate, TaskItemStatus.Todo);

        await _sut.UpdateDetailsAsync(readEarlier, CancellationToken.None);

        var saved = await _sut.GetByIdAsync(stored.Id, stored.UserId, CancellationToken.None);
        Assert.Equal("New title", saved?.Title);
        Assert.Equal(TaskItemStatus.InProgress, saved?.Status);
    }

    [Fact]
    public async Task UpdateDetailsAsync_AnotherUsersTask_ReturnsFalseAndKeepsTask()
    {
        var task = await AddTaskAsync(await AddUserAsync());
        var otherUserId = await AddUserAsync();
        var hijacked = TaskItem.Restore(task.Id, otherUserId, "Hijacked", null, null, task.Status);

        var found = await _sut.UpdateDetailsAsync(hijacked, CancellationToken.None);

        Assert.False(found);
        AssertSameTask(task, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateStatusAsync_ExpectedStatus_StoresOnlyTheStatus()
    {
        var userId = await AddUserAsync();
        var task = await AddTaskAsync(userId);
        var untouched = await AddTaskAsync(userId);
        var changed = TaskItem.Restore(
            task.Id, userId, "Title read earlier", null, null, TaskItemStatus.InProgress);

        var saved = await _sut.UpdateStatusAsync(changed, TaskItemStatus.Todo, CancellationToken.None);

        Assert.True(saved);
        var expected = TaskItem.Restore(
            task.Id, userId, task.Title, task.Description, task.DueDate, TaskItemStatus.InProgress);
        AssertSameTask(expected, await _sut.GetByIdAsync(task.Id, userId, CancellationToken.None));
        AssertSameTask(untouched, await _sut.GetByIdAsync(untouched.Id, userId, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateStatusAsync_StatusChangedMeanwhile_ReturnsFalseAndKeepsTask()
    {
        var task = await AddTaskAsync(await AddUserAsync(), status: TaskItemStatus.Done);
        var changed = TaskItem.Restore(
            task.Id, task.UserId, task.Title, task.Description, task.DueDate, TaskItemStatus.InProgress);

        var saved = await _sut.UpdateStatusAsync(changed, TaskItemStatus.Todo, CancellationToken.None);

        Assert.False(saved);
        AssertSameTask(task, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateStatusAsync_AnotherUsersTask_ReturnsFalseAndKeepsTask()
    {
        var task = await AddTaskAsync(await AddUserAsync());
        var otherUserId = await AddUserAsync();
        var hijacked = TaskItem.Restore(
            task.Id, otherUserId, task.Title, task.Description, task.DueDate, TaskItemStatus.InProgress);

        var saved = await _sut.UpdateStatusAsync(hijacked, TaskItemStatus.Todo, CancellationToken.None);

        Assert.False(saved);
        AssertSameTask(task, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteAsync_OwnTask_RemovesThatTaskOnly()
    {
        var userId = await AddUserAsync();
        var task = await AddTaskAsync(userId);
        var untouched = await AddTaskAsync(userId);

        var found = await _sut.DeleteAsync(task.Id, userId, CancellationToken.None);

        Assert.True(found);
        Assert.Equal(
            [untouched.Id],
            (await _sut.ListAsync(userId, null, CancellationToken.None)).Select(left => left.Id));
    }

    [Fact]
    public async Task DeleteAsync_UnknownId_ReturnsFalse()
    {
        Assert.False(await _sut.DeleteAsync(Guid.NewGuid(), await AddUserAsync(), CancellationToken.None));
    }

    [Fact]
    public async Task DeleteAsync_AnotherUsersTask_ReturnsFalseAndKeepsTask()
    {
        var task = await AddTaskAsync(await AddUserAsync());
        var otherUserId = await AddUserAsync();

        var found = await _sut.DeleteAsync(task.Id, otherUserId, CancellationToken.None);

        Assert.False(found);
        AssertSameTask(task, await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteUser_UserWithTasks_AlsoDeletesTheirTasksOnly()
    {
        var task = await AddTaskAsync(await AddUserAsync());
        var otherTask = await AddTaskAsync(await AddUserAsync());

        await DeleteUserAsync(task.UserId);

        Assert.Null(await _sut.GetByIdAsync(task.Id, task.UserId, CancellationToken.None));
        AssertSameTask(otherTask, await _sut.GetByIdAsync(otherTask.Id, otherTask.UserId, CancellationToken.None));
    }

    private static TaskItem CreateTask(
        Guid userId, DateOnly? dueDate = null, TaskItemStatus status = TaskItemStatus.Todo) =>
        TaskItem.Restore(Guid.NewGuid(), userId, "Write report", "Quarterly numbers", dueDate ?? DueDate, status);

    private static void AssertSameTask(TaskItem expected, TaskItem? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.UserId, actual.UserId);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Description, actual.Description);
        Assert.Equal(expected.DueDate, actual.DueDate);
        Assert.Equal(expected.Status, actual.Status);
    }

    private async Task<Guid> AddUserAsync()
    {
        var user = User.Create($"{Guid.NewGuid():N}@example.com", "Jane Doe", "stored-hash").Value;
        var saved = await fixture.CreateRepository().AddAsync(user, CancellationToken.None);
        Assert.True(saved.IsSuccess);
        return user.Id;
    }

    private async Task<TaskItem> AddTaskAsync(
        Guid userId, DateOnly? dueDate = null, TaskItemStatus status = TaskItemStatus.Todo)
    {
        var task = CreateTask(userId, dueDate, status);
        await _sut.AddAsync(task, CancellationToken.None);
        return task;
    }

    private async Task DeleteUserAsync(Guid userId)
    {
        await using var connection = fixture.ConnectionFactory.Create();
        await using var command = new SqlCommand("DELETE FROM dbo.Users WHERE Id = @Id;", connection);
        command.Parameters.Add(new SqlParameter("@Id", SqlDbType.UniqueIdentifier) { Value = userId });
        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();
    }
}
