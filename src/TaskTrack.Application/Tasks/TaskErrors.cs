using TaskTrack.Domain.Common;

namespace TaskTrack.Application.Tasks;

public static class TaskErrors
{
    public static readonly Error NotFound = Error.NotFound("TaskItem.NotFound", "Task was not found.");
}
