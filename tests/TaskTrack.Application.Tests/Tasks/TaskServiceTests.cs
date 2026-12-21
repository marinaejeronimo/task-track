using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using TaskTrack.Application.Abstractions;
using TaskTrack.Application.Tasks;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Tests.Tasks;

public class TaskServiceTests
{
    private const string Title = "Write report";
    private const string Description = "Quarterly numbers";

    private static readonly Guid UserId = Guid.Parse("6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11");
    private static readonly Guid OtherUserId = Guid.Parse("b2a9d7de-7d0c-4c43-8a39-5b7a3b1f0e22");
    private static readonly DateOnly Today = new(2026, 3, 10);

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TaskService _sut;

    public TaskServiceTests()
    {
        _tasks.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((TaskItem?)null);
        _tasks.UpdateDetailsAsync(Arg.Any<TaskItem>(), Arg.Any<CancellationToken>()).Returns(true);
        _tasks.UpdateStatusAsync(Arg.Any<TaskItem>(), Arg.Any<TaskItemStatus>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _sut = new TaskService(_tasks, _timeProvider);
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_ReturnsTodoTask()
    {
        var request = new CreateTaskRequest(Title, Description, Today.AddDays(2));

        var result = await _sut.CreateAsync(UserId, request, _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Equal(
            new TaskResponse(result.Value.Id, Title, Description, Today.AddDays(2), TaskItemStatus.Todo, false),
            result.Value);
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_SavesTaskForCurrentUser()
    {
        var request = new CreateTaskRequest(Title, Description, Today);

        var result = await _sut.CreateAsync(UserId, request, _cancellation.Token);

        await _tasks.Received(1).AddAsync(
            Arg.Is<TaskItem>(task =>
                task.Id == result.Value.Id
                && task.UserId == UserId
                && task.Title == Title
                && task.Description == Description
                && task.DueDate == Today),
            _cancellation.Token);
    }

    [Theory]
    [InlineData("", 0, "TaskItem.TitleRequired")]
    [InlineData(Title, -1, "TaskItem.DueDateInPast")]
    public async Task CreateAsync_InvalidRequest_ReturnsValidationErrorAndDoesNotSave(
        string title, int dueDaysFromToday, string expectedCode)
    {
        var request = new CreateTaskRequest(title, Description, Today.AddDays(dueDaysFromToday));

        var result = await _sut.CreateAsync(UserId, request, _cancellation.Token);

        AssertError(ErrorType.Validation, expectedCode, result);
        await _tasks.DidNotReceive().AddAsync(Arg.Any<TaskItem>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAsync_OwnTask_ReturnsTask()
    {
        var task = StoreTask(Today);

        var result = await _sut.GetAsync(task.Id, UserId, _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new TaskResponse(task.Id, Title, Description, Today, TaskItemStatus.Todo, false),
            result.Value);
    }

    [Fact]
    public async Task GetAsync_DueDateHasPassed_ReturnsOverdueTask()
    {
        var task = StoreTask(Today);
        _timeProvider.Advance(TimeSpan.FromDays(1));

        var result = await _sut.GetAsync(task.Id, UserId, _cancellation.Token);

        Assert.True(result.Value.IsOverdue);
    }

    [Fact]
    public async Task GetAsync_AnotherUsersTask_ReturnsNotFound()
    {
        var task = StoreTask();

        var result = await _sut.GetAsync(task.Id, OtherUserId, _cancellation.Token);

        AssertNotFound(result);
    }

    [Fact]
    public async Task ListAsync_NoStatus_ReturnsAllTasksOfUser()
    {
        var first = CreateTask(Today);
        var second = CreateTask();
        _tasks.ListAsync(UserId, null, _cancellation.Token).Returns([first, second]);

        var tasks = await _sut.ListAsync(UserId, null, _cancellation.Token);

        Assert.Equal([first.Id, second.Id], tasks.Select(task => task.Id));
    }

    [Theory]
    [InlineData(TaskItemStatus.Todo)]
    [InlineData(TaskItemStatus.InProgress)]
    [InlineData(TaskItemStatus.Done)]
    public async Task ListAsync_WithStatus_ReturnsOnlyTasksInThatStatus(TaskItemStatus status)
    {
        var match = CreateTask(status: status);
        _tasks.ListAsync(UserId, null, _cancellation.Token).Returns([match, CreateTask(), CreateTask()]);
        _tasks.ListAsync(UserId, status, _cancellation.Token).Returns([match]);

        var tasks = await _sut.ListAsync(UserId, status, _cancellation.Token);

        var response = Assert.Single(tasks);
        Assert.Equal(match.Id, response.Id);
        Assert.Equal(status, response.Status);
    }

    [Fact]
    public async Task ListAsync_DueDateHasPassed_MarksOnlyOverdueTasks()
    {
        var overdue = CreateTask(Today);
        var upcoming = CreateTask(Today.AddDays(5));
        _tasks.ListAsync(UserId, null, _cancellation.Token).Returns([overdue, upcoming]);
        _timeProvider.Advance(TimeSpan.FromDays(1));

        var tasks = await _sut.ListAsync(UserId, null, _cancellation.Token);

        Assert.Equal([true, false], tasks.Select(task => task.IsOverdue));
    }

    [Fact]
    public async Task UpdateAsync_OwnTask_SavesAndReturnsUpdatedTask()
    {
        var task = StoreTask(Today);
        var request = new UpdateTaskRequest("New title", null, Today.AddDays(1));

        var result = await _sut.UpdateAsync(task.Id, UserId, request, _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new TaskResponse(task.Id, "New title", null, Today.AddDays(1), TaskItemStatus.Todo, false),
            result.Value);
        await _tasks.Received(1).UpdateDetailsAsync(
            Arg.Is<TaskItem>(saved => saved.Id == task.Id && saved.UserId == UserId && saved.Title == "New title"),
            _cancellation.Token);
    }

    [Fact]
    public async Task UpdateAsync_InvalidRequest_ReturnsValidationErrorAndDoesNotSave()
    {
        var task = StoreTask();
        var request = new UpdateTaskRequest("", Description, null);

        var result = await _sut.UpdateAsync(task.Id, UserId, request, _cancellation.Token);

        AssertError(ErrorType.Validation, "TaskItem.TitleRequired", result);
        await AssertNothingUpdatedAsync();
    }

    [Theory]
    [InlineData("New title")]
    [InlineData("")]
    public async Task UpdateAsync_AnotherUsersTask_ReturnsNotFoundAndDoesNotSave(string title)
    {
        var task = StoreTask();
        var request = new UpdateTaskRequest(title, Description, null);

        var result = await _sut.UpdateAsync(task.Id, OtherUserId, request, _cancellation.Token);

        AssertNotFound(result);
        await AssertNothingUpdatedAsync();
    }

    [Fact]
    public async Task UpdateAsync_TaskDeletedBeforeSaving_ReturnsNotFound()
    {
        var task = StoreTask();
        _tasks.UpdateDetailsAsync(task, _cancellation.Token).Returns(false);
        var request = new UpdateTaskRequest("New title", Description, null);

        var result = await _sut.UpdateAsync(task.Id, UserId, request, _cancellation.Token);

        AssertNotFound(result);
    }

    [Fact]
    public async Task ChangeStatusAsync_ValidTransition_SavesAndReturnsNewStatus()
    {
        var task = StoreTask();

        var result = await _sut.ChangeStatusAsync(
            task.Id, UserId, new ChangeStatusRequest(TaskItemStatus.InProgress), _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(TaskItemStatus.InProgress, result.Value.Status);
        await _tasks.Received(1).UpdateStatusAsync(
            Arg.Is<TaskItem>(saved => saved.Id == task.Id && saved.Status == TaskItemStatus.InProgress),
            TaskItemStatus.Todo,
            _cancellation.Token);
    }

    [Fact]
    public async Task ChangeStatusAsync_InvalidTransition_ReturnsValidationErrorAndDoesNotSave()
    {
        var task = StoreTask();

        var result = await _sut.ChangeStatusAsync(
            task.Id, UserId, new ChangeStatusRequest(TaskItemStatus.Done), _cancellation.Token);

        AssertError(ErrorType.Validation, "TaskItem.InvalidStatusTransition", result);
        await AssertNothingUpdatedAsync();
    }

    [Fact]
    public async Task ChangeStatusAsync_AnotherUsersTask_ReturnsNotFoundAndDoesNotSave()
    {
        var task = StoreTask();

        var result = await _sut.ChangeStatusAsync(
            task.Id, OtherUserId, new ChangeStatusRequest(TaskItemStatus.InProgress), _cancellation.Token);

        AssertNotFound(result);
        await AssertNothingUpdatedAsync();
    }

    [Fact]
    public async Task ChangeStatusAsync_TaskDeletedBeforeSaving_ReturnsNotFound()
    {
        var task = CreateTask();
        _tasks.GetByIdAsync(task.Id, UserId, _cancellation.Token).Returns(task, (TaskItem?)null);
        _tasks.UpdateStatusAsync(task, TaskItemStatus.Todo, _cancellation.Token).Returns(false);

        var result = await _sut.ChangeStatusAsync(
            task.Id, UserId, new ChangeStatusRequest(TaskItemStatus.InProgress), _cancellation.Token);

        AssertNotFound(result);
    }

    [Fact]
    public async Task ChangeStatusAsync_StatusChangedBeforeSaving_ReturnsConflict()
    {
        var task = StoreTask();
        _tasks.UpdateStatusAsync(task, TaskItemStatus.Todo, _cancellation.Token).Returns(false);

        var result = await _sut.ChangeStatusAsync(
            task.Id, UserId, new ChangeStatusRequest(TaskItemStatus.InProgress), _cancellation.Token);

        AssertError(ErrorType.Conflict, "TaskItem.StatusChanged", result);
    }

    [Fact]
    public async Task DeleteAsync_OwnTask_ReturnsSuccess()
    {
        var id = Guid.NewGuid();
        _tasks.DeleteAsync(id, UserId, _cancellation.Token).Returns(true);

        var result = await _sut.DeleteAsync(id, UserId, _cancellation.Token);

        Assert.True(result.IsSuccess);
        await _tasks.Received(1).DeleteAsync(id, UserId, _cancellation.Token);
    }

    [Fact]
    public async Task DeleteAsync_AnotherUsersTask_ReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _tasks.DeleteAsync(id, UserId, _cancellation.Token).Returns(true);
        _tasks.DeleteAsync(id, OtherUserId, _cancellation.Token).Returns(false);

        var result = await _sut.DeleteAsync(id, OtherUserId, _cancellation.Token);

        AssertNotFound(result);
        await _tasks.DidNotReceive().DeleteAsync(id, UserId, Arg.Any<CancellationToken>());
    }

    private static void AssertNotFound(Result result) =>
        AssertError(ErrorType.NotFound, "TaskItem.NotFound", result);

    private static void AssertError(ErrorType expectedType, string expectedCode, Result result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
        Assert.Equal(expectedType, result.Error.Type);
    }

    private async Task AssertNothingUpdatedAsync()
    {
        await _tasks.DidNotReceive().UpdateDetailsAsync(Arg.Any<TaskItem>(), Arg.Any<CancellationToken>());
        await _tasks.DidNotReceive().UpdateStatusAsync(
            Arg.Any<TaskItem>(), Arg.Any<TaskItemStatus>(), Arg.Any<CancellationToken>());
    }

    // Found only when the owner asks for it, as the repository contract requires.
    private TaskItem StoreTask(DateOnly? dueDate = null)
    {
        var task = CreateTask(dueDate);
        _tasks.GetByIdAsync(task.Id, UserId, _cancellation.Token).Returns(task);
        return task;
    }

    private TaskItem CreateTask(DateOnly? dueDate = null, TaskItemStatus status = TaskItemStatus.Todo)
    {
        var task = TaskItem.Create(UserId, Title, Description, dueDate, _timeProvider).Value;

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
