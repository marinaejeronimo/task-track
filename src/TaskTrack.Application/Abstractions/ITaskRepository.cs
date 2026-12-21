using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Abstractions;

/// <summary>Every read and write is scoped to the owner, so another user's task looks like a missing one.</summary>
public interface ITaskRepository
{
    Task<TaskItem?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>Lists the user's tasks, or only those in <paramref name="status"/> when it is given.</summary>
    Task<IReadOnlyList<TaskItem>> ListAsync(Guid userId, TaskItemStatus? status, CancellationToken cancellationToken);

    Task AddAsync(TaskItem task, CancellationToken cancellationToken);

    /// <summary>Saves the title, description and due date, and leaves the stored status as it is.</summary>
    /// <returns><c>false</c> when the owner has no such task, for example because it was just deleted.</returns>
    Task<bool> UpdateDetailsAsync(TaskItem task, CancellationToken cancellationToken);

    /// <summary>Saves only the status, and only while the stored one is still <paramref name="expectedStatus"/>.</summary>
    /// <returns><c>false</c> when the owner has no such task or its status has changed meanwhile.</returns>
    Task<bool> UpdateStatusAsync(TaskItem task, TaskItemStatus expectedStatus, CancellationToken cancellationToken);

    /// <returns><c>false</c> when the user has no such task.</returns>
    Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken);
}
