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

    public string Title { get; }

    public string? Description { get; }

    public DateOnly? DueDate { get; }

    public TaskItemStatus Status { get; private set; }

    public static Result<TaskItem> Create(
        Guid userId,
        string title,
        string? description,
        DateOnly? dueDate,
        TimeProvider timeProvider)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return Result<TaskItem>.Failure(TaskItemErrors.TitleRequired);
        }

        if (title.Length > TitleMaxLength)
        {
            return Result<TaskItem>.Failure(TaskItemErrors.TitleTooLong);
        }

        if (description?.Length > DescriptionMaxLength)
        {
            return Result<TaskItem>.Failure(TaskItemErrors.DescriptionTooLong);
        }

        if (dueDate < GetToday(timeProvider))
        {
            return Result<TaskItem>.Failure(TaskItemErrors.DueDateInPast);
        }

        return Result<TaskItem>.Success(
            new TaskItem(Guid.NewGuid(), userId, title, description, dueDate, TaskItemStatus.Todo));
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

    private static bool IsValidTransition(TaskItemStatus from, TaskItemStatus to) => (from, to) is
        (TaskItemStatus.Todo, TaskItemStatus.InProgress) or
        (TaskItemStatus.InProgress, TaskItemStatus.Done) or
        (TaskItemStatus.Done, TaskItemStatus.Todo);

    // "Today" is the UTC date, so the rules do not depend on the server's time zone.
    private static DateOnly GetToday(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
}
