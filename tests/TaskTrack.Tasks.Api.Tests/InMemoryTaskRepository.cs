using System.Collections.Concurrent;
using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Tasks.Api.Tests;

/// <summary>Stores and returns copies, so a change is kept only when it is saved, as in a real database.</summary>
public sealed class InMemoryTaskRepository : ITaskRepository
{
    private readonly ConcurrentDictionary<Guid, TaskItem> _tasks = new();

    public Task<TaskItem?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Find(id, userId) is { } task ? Copy(task) : null);

    public Task<IReadOnlyList<TaskItem>> ListAsync(
        Guid userId, TaskItemStatus? status, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TaskItem>>(_tasks.Values
            .Where(task => task.UserId == userId && (status is null || task.Status == status))
            .Select(Copy)
            .ToList());

    public Task AddAsync(TaskItem task, CancellationToken cancellationToken)
    {
        _tasks[task.Id] = Copy(task);
        return Task.CompletedTask;
    }

    public Task<bool> UpdateDetailsAsync(TaskItem task, CancellationToken cancellationToken)
    {
        var stored = Find(task.Id, task.UserId);
        if (stored is not null)
        {
            _tasks[task.Id] = TaskItem.Restore(
                task.Id, task.UserId, task.Title, task.Description, task.DueDate, stored.Status);
        }

        return Task.FromResult(stored is not null);
    }

    public Task<bool> UpdateStatusAsync(
        TaskItem task, TaskItemStatus expectedStatus, CancellationToken cancellationToken)
    {
        var stored = Find(task.Id, task.UserId);
        if (stored?.Status != expectedStatus)
        {
            return Task.FromResult(false);
        }

        _tasks[task.Id] = TaskItem.Restore(
            stored.Id, stored.UserId, stored.Title, stored.Description, stored.DueDate, task.Status);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Find(id, userId) is not null && _tasks.TryRemove(id, out _));

    private static TaskItem Copy(TaskItem task) =>
        TaskItem.Restore(task.Id, task.UserId, task.Title, task.Description, task.DueDate, task.Status);

    private TaskItem? Find(Guid id, Guid userId) =>
        _tasks.TryGetValue(id, out var task) && task.UserId == userId ? task : null;
}
