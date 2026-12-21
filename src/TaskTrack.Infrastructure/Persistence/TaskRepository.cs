using System.Data;
using Microsoft.Data.SqlClient;
using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Persistence;

internal sealed class TaskRepository(SqlConnectionFactory connectionFactory) : ITaskRepository
{
    private const string SelectByIdSql =
        """
        SELECT Id, UserId, Title, Description, DueDate, Status
        FROM dbo.Tasks
        WHERE Id = @Id AND UserId = @UserId;
        """;

    private const string ListSql =
        """
        SELECT Id, UserId, Title, Description, DueDate, Status
        FROM dbo.Tasks
        WHERE UserId = @UserId AND (@Status IS NULL OR Status = @Status)
        ORDER BY CASE WHEN DueDate IS NULL THEN 1 ELSE 0 END, DueDate, Title, Id;
        """;

    private const string InsertSql =
        """
        INSERT INTO dbo.Tasks (Id, UserId, Title, Description, DueDate, Status)
        VALUES (@Id, @UserId, @Title, @Description, @DueDate, @Status);
        """;

    private const string UpdateDetailsSql =
        """
        UPDATE dbo.Tasks
        SET Title = @Title, Description = @Description, DueDate = @DueDate
        WHERE Id = @Id AND UserId = @UserId;
        """;

    private const string UpdateStatusSql =
        """
        UPDATE dbo.Tasks
        SET Status = @Status
        WHERE Id = @Id AND UserId = @UserId AND Status = @ExpectedStatus;
        """;

    private const string DeleteSql = "DELETE FROM dbo.Tasks WHERE Id = @Id AND UserId = @UserId;";

    public async Task<TaskItem?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        var tasks = await QueryAsync(SelectByIdSql, [IdParameter(id), UserIdParameter(userId)], cancellationToken);

        return tasks.SingleOrDefault();
    }

    public async Task<IReadOnlyList<TaskItem>> ListAsync(
        Guid userId, TaskItemStatus? status, CancellationToken cancellationToken) =>
        await QueryAsync(ListSql, [UserIdParameter(userId), StatusParameter("@Status", status)], cancellationToken);

    public Task AddAsync(TaskItem task, CancellationToken cancellationToken) =>
        ExecuteAsync(InsertSql, [.. DetailsParameters(task), StatusParameter("@Status", task.Status)], cancellationToken);

    public async Task<bool> UpdateDetailsAsync(TaskItem task, CancellationToken cancellationToken) =>
        await ExecuteAsync(UpdateDetailsSql, DetailsParameters(task), cancellationToken) > 0;

    public async Task<bool> UpdateStatusAsync(
        TaskItem task, TaskItemStatus expectedStatus, CancellationToken cancellationToken) =>
        await ExecuteAsync(
            UpdateStatusSql,
            [
                IdParameter(task.Id),
                UserIdParameter(task.UserId),
                StatusParameter("@Status", task.Status),
                StatusParameter("@ExpectedStatus", expectedStatus),
            ],
            cancellationToken) > 0;

    public async Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        await ExecuteAsync(DeleteSql, [IdParameter(id), UserIdParameter(userId)], cancellationToken) > 0;

    private async Task<List<TaskItem>> QueryAsync(
        string sql, SqlParameter[] parameters, CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);

        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var tasks = new List<TaskItem>();
        while (await reader.ReadAsync(cancellationToken))
        {
            tasks.Add(TaskMapper.Map(reader));
        }

        return tasks;
    }

    private async Task<int> ExecuteAsync(string sql, SqlParameter[] parameters, CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);

        await connection.OpenAsync(cancellationToken);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static SqlParameter[] DetailsParameters(TaskItem task) =>
    [
        IdParameter(task.Id),
        UserIdParameter(task.UserId),
        new("@Title", SqlDbType.NVarChar, TaskItem.TitleMaxLength) { Value = task.Title },
        new("@Description", SqlDbType.NVarChar, TaskItem.DescriptionMaxLength)
        {
            Value = (object?)task.Description ?? DBNull.Value,
        },
        new("@DueDate", SqlDbType.Date) { Value = (object?)task.DueDate ?? DBNull.Value },
    ];

    private static SqlParameter IdParameter(Guid id) =>
        new("@Id", SqlDbType.UniqueIdentifier) { Value = id };

    private static SqlParameter UserIdParameter(Guid userId) =>
        new("@UserId", SqlDbType.UniqueIdentifier) { Value = userId };

    private static SqlParameter StatusParameter(string name, TaskItemStatus? status) =>
        new(name, SqlDbType.TinyInt) { Value = status is null ? DBNull.Value : (byte)status };
}
