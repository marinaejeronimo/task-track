using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Tasks;

public sealed class TaskService(ITaskRepository tasks, TimeProvider timeProvider) : ITaskService
{
    public async Task<Result<TaskResponse>> CreateAsync(
        Guid userId,
        CreateTaskRequest request,
        CancellationToken cancellationToken)
    {
        var creation = TaskItem.Create(userId, request.Title, request.Description, request.DueDate, timeProvider);
        if (creation.IsFailure)
        {
            return Result<TaskResponse>.Failure(creation.Error);
        }

        await tasks.AddAsync(creation.Value, cancellationToken);

        return Result<TaskResponse>.Success(ToResponse(creation.Value));
    }

    public async Task<Result<TaskResponse>> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        var task = await tasks.GetByIdAsync(id, userId, cancellationToken);

        return task is null
            ? Result<TaskResponse>.Failure(TaskErrors.NotFound)
            : Result<TaskResponse>.Success(ToResponse(task));
    }

    public async Task<IReadOnlyList<TaskResponse>> ListAsync(
        Guid userId,
        TaskItemStatus? status,
        CancellationToken cancellationToken)
    {
        var userTasks = await tasks.ListAsync(userId, status, cancellationToken);

        return userTasks.Select(ToResponse).ToList();
    }

    public Task<Result<TaskResponse>> UpdateAsync(
        Guid id,
        Guid userId,
        UpdateTaskRequest request,
        CancellationToken cancellationToken) =>
        ModifyAsync(
            id,
            userId,
            task => task.Update(request.Title, request.Description, request.DueDate, timeProvider),
            cancellationToken);

    public Task<Result<TaskResponse>> ChangeStatusAsync(
        Guid id,
        Guid userId,
        ChangeStatusRequest request,
        CancellationToken cancellationToken) =>
        ModifyAsync(id, userId, task => task.ChangeStatus(request.Status), cancellationToken);

    public async Task<Result> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        await tasks.DeleteAsync(id, userId, cancellationToken)
            ? Result.Success()
            : Result.Failure(TaskErrors.NotFound);

    private async Task<Result<TaskResponse>> ModifyAsync(
        Guid id,
        Guid userId,
        Func<TaskItem, Result> modify,
        CancellationToken cancellationToken)
    {
        var task = await tasks.GetByIdAsync(id, userId, cancellationToken);
        if (task is null)
        {
            return Result<TaskResponse>.Failure(TaskErrors.NotFound);
        }

        var modification = modify(task);
        if (modification.IsFailure)
        {
            return Result<TaskResponse>.Failure(modification.Error);
        }

        // The task may have been deleted since it was read.
        return await tasks.UpdateAsync(task, cancellationToken)
            ? Result<TaskResponse>.Success(ToResponse(task))
            : Result<TaskResponse>.Failure(TaskErrors.NotFound);
    }

    private TaskResponse ToResponse(TaskItem task) =>
        new(task.Id, task.Title, task.Description, task.DueDate, task.Status, task.IsOverdue(timeProvider));
}
