namespace TaskTrack.Domain.Entities;

/// <summary>The numbers are stored with each task, so they must not change.</summary>
public enum TaskItemStatus
{
    Todo = 0,
    InProgress = 1,
    Done = 2,
}
