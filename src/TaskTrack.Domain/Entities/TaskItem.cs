using TaskTrack.Domain.Common;
using TaskTrack.Domain.Errors;

namespace TaskTrack.Domain.Entities;

public sealed class TaskItem
{
    public const int TitleMaxLength = 100;

    public const int DescriptionMaxLength = 1000;

    private TaskItem(
        Guid id,
        Guid userId,
        string title,
        string? description,
        DateOnly? dueDate,
        TaskItemStatus status)
    {
        Id = id;
        UserId = userId;
        Title = title;
        Description = description;
        DueDate = dueDate;
        Status = status;
    }

    public Guid Id { get; }

    public Guid UserId { get; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public TaskItemStatus Status { get; private set; }

    public static Result<TaskItem> Create(
        Guid userId,
        string title,
        string? description,
        DateOnly? dueDate,
        TimeProvider timeProvider)
    {
        var error = ValidateText(title, description) ?? ValidateDueDate(dueDate, timeProvider);
        if (error is not null)
        {
            return Result<TaskItem>.Failure(error);
        }

        return Result<TaskItem>.Success(
            new TaskItem(Guid.NewGuid(), userId, title, description, dueDate, TaskItemStatus.Todo));
    }

    /// <summary>Rebuilds a task already validated and stored. Use <see cref="Create"/> for new tasks.</summary>
    public static TaskItem Restore(
        Guid id,
        Guid userId,
        string title,
        string? description,
        DateOnly? dueDate,
        TaskItemStatus status) => new(id, userId, title, description, dueDate, status);

    public Result Update(string title, string? description, DateOnly? dueDate, TimeProvider timeProvider)
    {
        var error = ValidateText(title, description);

        // An overdue task can still be edited, as long as its due date is not moved to another past date.
        if (error is null && dueDate != DueDate)
        {
            error = ValidateDueDate(dueDate, timeProvider);
        }

        if (error is not null)
        {
            return Result.Failure(error);
        }

        Title = title;
        Description = description;
        DueDate = dueDate;
        return Result.Success();
    }

    public Result ChangeStatus(TaskItemStatus newStatus)
    {
        if (!IsValidTransition(Status, newStatus))
        {
            return Result.Failure(TaskItemErrors.InvalidStatusTransition(Status, newStatus));
        }

        Status = newStatus;
        return Result.Success();
    }

    public bool IsOverdue(TimeProvider timeProvider) =>
        Status != TaskItemStatus.Done && DueDate < GetToday(timeProvider);

    private static Error? ValidateText(string title, string? description)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return TaskItemErrors.TitleRequired;
        }

        if (title.Length > TitleMaxLength)
        {
            return TaskItemErrors.TitleTooLong;
        }

        return description?.Length > DescriptionMaxLength ? TaskItemErrors.DescriptionTooLong : null;
    }

    private static Error? ValidateDueDate(DateOnly? dueDate, TimeProvider timeProvider) =>
        dueDate < GetToday(timeProvider) ? TaskItemErrors.DueDateInPast : null;

    private static bool IsValidTransition(TaskItemStatus from, TaskItemStatus to) => (from, to) is
        (TaskItemStatus.Todo, TaskItemStatus.InProgress) or
        (TaskItemStatus.InProgress, TaskItemStatus.Done) or
        (TaskItemStatus.Done, TaskItemStatus.Todo);

    // "Today" is the UTC date, so the rules do not depend on the server's time zone.
    private static DateOnly GetToday(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
}
