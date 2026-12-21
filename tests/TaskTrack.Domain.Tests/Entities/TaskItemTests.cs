using Microsoft.Extensions.Time.Testing;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Domain.Tests.Entities;

public class TaskItemTests
{
    private const string ValidTitle = "Write report";
    private const string ValidDescription = "Quarterly numbers";

    private static readonly Guid UserId = Guid.Parse("6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11");
    private static readonly DateOnly Today = new(2026, 3, 10);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_ValidInput_ReturnsTodoTaskWithGivenValues()
    {
        var dueDate = Today.AddDays(5);

        var result = TaskItem.Create(UserId, ValidTitle, ValidDescription, dueDate, _timeProvider);

        Assert.True(result.IsSuccess);
        var task = result.Value;
        Assert.NotEqual(Guid.Empty, task.Id);
        Assert.Equal(UserId, task.UserId);
        Assert.Equal(ValidTitle, task.Title);
        Assert.Equal(ValidDescription, task.Description);
        Assert.Equal(dueDate, task.DueDate);
        Assert.Equal(TaskItemStatus.Todo, task.Status);
    }

    [Fact]
    public void Create_TwoValidTasks_AssignsDifferentIds()
    {
        var first = CreateTask();
        var second = CreateTask();

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Create_NoDescriptionAndNoDueDate_ReturnsSuccess()
    {
        var result = TaskItem.Create(UserId, ValidTitle, null, null, _timeProvider);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Description);
        Assert.Null(result.Value.DueDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Create_EmptyTitle_ReturnsValidationError(string? title)
    {
        var result = TaskItem.Create(UserId, title!, ValidDescription, null, _timeProvider);

        AssertValidationError("TaskItem.TitleRequired", result);
    }

    [Fact]
    public void Create_TitleWithExactly100Characters_ReturnsSuccess()
    {
        var result = TaskItem.Create(UserId, new string('a', 100), ValidDescription, null, _timeProvider);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_TitleOver100Characters_ReturnsValidationError()
    {
        var result = TaskItem.Create(UserId, new string('a', 101), ValidDescription, null, _timeProvider);

        AssertValidationError("TaskItem.TitleTooLong", result);
    }

    [Fact]
    public void Create_DescriptionWithExactly1000Characters_ReturnsSuccess()
    {
        var result = TaskItem.Create(UserId, ValidTitle, new string('a', 1000), null, _timeProvider);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_DescriptionOver1000Characters_ReturnsValidationError()
    {
        var result = TaskItem.Create(UserId, ValidTitle, new string('a', 1001), null, _timeProvider);

        AssertValidationError("TaskItem.DescriptionTooLong", result);
    }

    [Fact]
    public void Create_DueDateToday_ReturnsSuccess()
    {
        var result = TaskItem.Create(UserId, ValidTitle, ValidDescription, Today, _timeProvider);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_DueDateBeforeToday_ReturnsValidationError()
    {
        var result = TaskItem.Create(UserId, ValidTitle, ValidDescription, Today.AddDays(-1), _timeProvider);

        AssertValidationError("TaskItem.DueDateInPast", result);
    }

    [Fact]
    public void Create_ServerTimeZoneBehindUtc_UsesUtcDateAsToday()
    {
        // 22:00 on March 10 in UTC-3, already March 11 in UTC.
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 3, 11, 1, 0, 0, TimeSpan.Zero));
        timeProvider.SetLocalTimeZone(
            TimeZoneInfo.CreateCustomTimeZone("UTC-3", TimeSpan.FromHours(-3), "UTC-3", "UTC-3"));

        var result = TaskItem.Create(UserId, ValidTitle, ValidDescription, new DateOnly(2026, 3, 10), timeProvider);

        AssertValidationError("TaskItem.DueDateInPast", result);
    }

    [Fact]
    public void Restore_StoredValues_ReturnsTaskWithSameValues()
    {
        var id = Guid.NewGuid();

        var task = TaskItem.Restore(
            id, UserId, ValidTitle, ValidDescription, Today.AddDays(-30), TaskItemStatus.InProgress);

        Assert.Equal(id, task.Id);
        Assert.Equal(UserId, task.UserId);
        Assert.Equal(ValidTitle, task.Title);
        Assert.Equal(ValidDescription, task.Description);
        Assert.Equal(Today.AddDays(-30), task.DueDate);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
    }

    [Fact]
    public void Update_ValidInput_ReplacesEditableValuesOnly()
    {
        var task = CreateTask(dueDate: Today, status: TaskItemStatus.InProgress);
        var id = task.Id;

        var result = task.Update("New title", "New description", Today.AddDays(3), _timeProvider);

        Assert.True(result.IsSuccess);
        Assert.Equal("New title", task.Title);
        Assert.Equal("New description", task.Description);
        Assert.Equal(Today.AddDays(3), task.DueDate);
        Assert.Equal(id, task.Id);
        Assert.Equal(UserId, task.UserId);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
    }

    [Fact]
    public void Update_NoDescriptionAndNoDueDate_ClearsBoth()
    {
        var task = CreateTask(dueDate: Today);

        var result = task.Update(ValidTitle, null, null, _timeProvider);

        Assert.True(result.IsSuccess);
        Assert.Null(task.Description);
        Assert.Null(task.DueDate);
    }

    [Theory]
    [InlineData(0, 10, 0, "TaskItem.TitleRequired")]
    [InlineData(101, 10, 0, "TaskItem.TitleTooLong")]
    [InlineData(10, 1001, 0, "TaskItem.DescriptionTooLong")]
    [InlineData(10, 10, -1, "TaskItem.DueDateInPast")]
    public void Update_InvalidInput_ReturnsValidationErrorAndKeepsValues(
        int titleLength,
        int descriptionLength,
        int dueDaysFromToday,
        string expectedCode)
    {
        var task = CreateTask(dueDate: Today.AddDays(5));

        var result = task.Update(
            new string('a', titleLength),
            new string('b', descriptionLength),
            Today.AddDays(dueDaysFromToday),
            _timeProvider);

        AssertValidationError(expectedCode, result);
        Assert.Equal(ValidTitle, task.Title);
        Assert.Equal(ValidDescription, task.Description);
        Assert.Equal(Today.AddDays(5), task.DueDate);
    }

    [Fact]
    public void Update_OverdueTaskKeepingItsDueDate_ReturnsSuccess()
    {
        var task = CreateTask(dueDate: Today);
        _timeProvider.Advance(TimeSpan.FromDays(3));

        var result = task.Update("New title", ValidDescription, Today, _timeProvider);

        Assert.True(result.IsSuccess);
        Assert.Equal("New title", task.Title);
        Assert.Equal(Today, task.DueDate);
    }

    [Fact]
    public void Update_OverdueTaskWithAnotherPastDueDate_ReturnsValidationError()
    {
        var task = CreateTask(dueDate: Today);
        _timeProvider.Advance(TimeSpan.FromDays(3));

        var result = task.Update(ValidTitle, ValidDescription, Today.AddDays(1), _timeProvider);

        AssertValidationError("TaskItem.DueDateInPast", result);
        Assert.Equal(Today, task.DueDate);
    }

    [Theory]
    [InlineData(TaskItemStatus.Todo, TaskItemStatus.InProgress)]
    [InlineData(TaskItemStatus.Todo, TaskItemStatus.Done)]
    [InlineData(TaskItemStatus.InProgress, TaskItemStatus.Todo)]
    [InlineData(TaskItemStatus.InProgress, TaskItemStatus.Done)]
    [InlineData(TaskItemStatus.Done, TaskItemStatus.Todo)]
    [InlineData(TaskItemStatus.Done, TaskItemStatus.InProgress)]
    public void ChangeStatus_AnyOtherStatus_UpdatesStatus(TaskItemStatus from, TaskItemStatus to)
    {
        var task = CreateTask(status: from);

        var result = task.ChangeStatus(to);

        Assert.True(result.IsSuccess);
        Assert.Equal(to, task.Status);
    }

    [Theory]
    [InlineData(TaskItemStatus.Todo, TaskItemStatus.Todo)]
    [InlineData(TaskItemStatus.InProgress, TaskItemStatus.InProgress)]
    [InlineData(TaskItemStatus.Done, TaskItemStatus.Done)]
    [InlineData(TaskItemStatus.Todo, (TaskItemStatus)99)]
    public void ChangeStatus_SameOrUnknownStatus_ReturnsValidationErrorAndKeepsStatus(
        TaskItemStatus from,
        TaskItemStatus to)
    {
        var task = CreateTask(status: from);

        var result = task.ChangeStatus(to);

        AssertValidationError("TaskItem.InvalidStatusTransition", result);
        Assert.Equal(from, task.Status);
    }

    [Theory]
    [InlineData(TaskItemStatus.Todo, true)]
    [InlineData(TaskItemStatus.InProgress, true)]
    [InlineData(TaskItemStatus.Done, false)]
    public void IsOverdue_DueDateBeforeToday_ReturnsTrueUnlessDone(TaskItemStatus status, bool expected)
    {
        var task = CreateTask(dueDate: Today, status: status);
        _timeProvider.Advance(TimeSpan.FromDays(1));

        Assert.Equal(expected, task.IsOverdue(_timeProvider));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void IsOverdue_DueDateTodayOrLater_ReturnsFalse(int daysFromToday)
    {
        var task = CreateTask(dueDate: Today.AddDays(daysFromToday));

        Assert.False(task.IsOverdue(_timeProvider));
    }

    [Fact]
    public void IsOverdue_NoDueDate_ReturnsFalse()
    {
        var task = CreateTask(dueDate: null);

        Assert.False(task.IsOverdue(_timeProvider));
    }

    private static void AssertValidationError(string expectedCode, Result result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    // Reaches the wanted status one step at a time, as a user would.
    private TaskItem CreateTask(DateOnly? dueDate = null, TaskItemStatus status = TaskItemStatus.Todo)
    {
        var task = TaskItem.Create(UserId, ValidTitle, ValidDescription, dueDate, _timeProvider).Value;

        if (status is TaskItemStatus.InProgress or TaskItemStatus.Done)
        {
            Assert.True(task.ChangeStatus(TaskItemStatus.InProgress).IsSuccess);
        }

        if (status is TaskItemStatus.Done)
        {
            Assert.True(task.ChangeStatus(TaskItemStatus.Done).IsSuccess);
        }

        return task;
    }
}
