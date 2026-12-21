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

    public async Task<Result<TaskResponse>> UpdateAsync(
        Guid id,
        Guid userId,
        UpdateTaskRequest request,
        CancellationToken cancellationToken)
    {
        var task = await tasks.GetByIdAsync(id, userId, cancellationToken);
        if (task is null)
        {
            return Result<TaskResponse>.Failure(TaskErrors.NotFound);
        }

        var update = task.Update(request.Title, request.Description, request.DueDate, timeProvider);
        if (update.IsFailure)
        {
            return Result<TaskResponse>.Failure(update.Error);
        }

        // The task may have been deleted since it was read.
        return await tasks.UpdateDetailsAsync(task, cancellationToken)
            ? Result<TaskResponse>.Success(ToResponse(task))
            : Result<TaskResponse>.Failure(TaskErrors.NotFound);
    }

    public async Task<Result<TaskResponse>> ChangeStatusAsync(
        Guid id,
        Guid userId,
        ChangeStatusRequest request,
        CancellationToken cancellationToken)
    {
        var task = await tasks.GetByIdAsync(id, userId, cancellationToken);
        if (task is null)
        {
            return Result<TaskResponse>.Failure(TaskErrors.NotFound);
        }

        var previousStatus = task.Status;
        var change = task.ChangeStatus(request.Status);
        if (change.IsFailure)
        {
            return Result<TaskResponse>.Failure(change.Error);
        }

        if (await tasks.UpdateStatusAsync(task, previousStatus, cancellationToken))
        {
            return Result<TaskResponse>.Success(ToResponse(task));
        }

        // Another request deleted the task or changed its status since it was read.
        var current = await tasks.GetByIdAsync(id, userId, cancellationToken);
        return Result<TaskResponse>.Failure(current is null ? TaskErrors.NotFound : TaskErrors.StatusChanged);
    }

    public async Task<Result> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        await tasks.DeleteAsync(id, userId, cancellationToken)
            ? Result.Success()
            : Result.Failure(TaskErrors.NotFound);

    private TaskResponse ToResponse(TaskItem task) =>
        new(task.Id, task.Title, task.Description, task.DueDate, task.Status, task.IsOverdue(timeProvider));
}
