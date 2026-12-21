using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Domain.Errors;

public static class TaskItemErrors
{
    public static readonly Error TitleRequired =
        Error.Validation("TaskItem.TitleRequired", "Title is required.");

    public static readonly Error TitleTooLong =
        Error.Validation("TaskItem.TitleTooLong", $"Title must be at most {TaskItem.TitleMaxLength} characters.");

    public static readonly Error DescriptionTooLong =
        Error.Validation(
            "TaskItem.DescriptionTooLong",
            $"Description must be at most {TaskItem.DescriptionMaxLength} characters.");

    public static readonly Error DueDateInPast =
        Error.Validation("TaskItem.DueDateInPast", "Due date cannot be in the past.");

    public static Error InvalidStatusTransition(TaskItemStatus from, TaskItemStatus to) =>
        Error.Validation("TaskItem.InvalidStatusTransition", $"Status cannot change from {from} to {to}.");
}
