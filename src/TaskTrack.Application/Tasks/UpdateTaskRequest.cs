namespace TaskTrack.Application.Tasks;

public sealed record UpdateTaskRequest(string Title, string? Description, DateOnly? DueDate);
