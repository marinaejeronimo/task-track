using TaskTrack.Domain.Common;

namespace TaskTrack.Application.Tasks;

public static class TaskErrors
{
    public static readonly Error NotFound = Error.NotFound("TaskItem.NotFound", "Task was not found.");

    public static readonly Error StatusChanged = Error.Conflict(
        "TaskItem.StatusChanged", "The task status was changed by another request. Reload the task and try again.");
}
