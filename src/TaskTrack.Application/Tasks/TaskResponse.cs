using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Tasks;

public sealed record TaskResponse(
    Guid Id,
    string Title,
    string? Description,
    DateOnly? DueDate,
    TaskItemStatus Status,
    bool IsOverdue);
