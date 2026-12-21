namespace TaskTrack.Application.Tasks;

public sealed record CreateTaskRequest(string Title, string? Description, DateOnly? DueDate);
