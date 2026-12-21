using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Tasks;

public interface ITaskService
{
    Task<Result<TaskResponse>> CreateAsync(Guid userId, CreateTaskRequest request, CancellationToken cancellationToken);

    Task<Result<TaskResponse>> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TaskResponse>> ListAsync(
        Guid userId,
        TaskItemStatus? status,
        CancellationToken cancellationToken);

    Task<Result<TaskResponse>> UpdateAsync(
        Guid id,
        Guid userId,
        UpdateTaskRequest request,
        CancellationToken cancellationToken);

    Task<Result<TaskResponse>> ChangeStatusAsync(
        Guid id,
        Guid userId,
        ChangeStatusRequest request,
        CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken);
}
