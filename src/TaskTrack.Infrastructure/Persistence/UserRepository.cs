using System.Data;
using Microsoft.Data.SqlClient;
using TaskTrack.Application.Abstractions;
using TaskTrack.Application.Auth;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Persistence;

internal sealed class UserRepository(SqlConnectionFactory connectionFactory) : IUserRepository
{
    private const int UniqueConstraintViolation = 2627;
    private const string EmailConstraintName = "UQ_Users_Email";
    private const int PasswordHashMaxLength = 256;

    private const string SelectByEmailSql =
        "SELECT Id, Email, Name, PasswordHash FROM dbo.Users WHERE Email = @Email;";

    private const string SelectByIdSql =
        "SELECT Id, Email, Name, PasswordHash FROM dbo.Users WHERE Id = @Id;";

    private const string InsertSql =
        "INSERT INTO dbo.Users (Id, Email, Name, PasswordHash) VALUES (@Id, @Email, @Name, @PasswordHash);";

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        QuerySingleAsync(SelectByEmailSql, EmailParameter(email), cancellationToken);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        QuerySingleAsync(SelectByIdSql, IdParameter(id), cancellationToken);

    public async Task<Result> AddAsync(User user, CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        await using var command = new SqlCommand(InsertSql, connection);
        command.Parameters.Add(IdParameter(user.Id));
        command.Parameters.Add(EmailParameter(user.Email));
        command.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, User.NameMaxLength) { Value = user.Name });
        command.Parameters.Add(new SqlParameter("@PasswordHash", SqlDbType.NVarChar, PasswordHashMaxLength)
        {
            Value = user.PasswordHash,
        });

        await connection.OpenAsync(cancellationToken);
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
            return Result.Success();
        }
        catch (SqlException exception) when (IsDuplicateEmail(exception))
        {
            return Result.Failure(AuthErrors.EmailAlreadyRegistered);
        }
    }

    private async Task<User?> QuerySingleAsync(string sql, SqlParameter parameter, CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add(parameter);

        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken) ? UserMapper.Map(reader) : null;
    }

    // A primary key violation has the same error number, so the constraint name is checked too.
    private static bool IsDuplicateEmail(SqlException exception) =>
        exception.Number == UniqueConstraintViolation
        && exception.Message.Contains(EmailConstraintName, StringComparison.Ordinal);

    private static SqlParameter IdParameter(Guid id) =>
        new("@Id", SqlDbType.UniqueIdentifier) { Value = id };

    private static SqlParameter EmailParameter(string email) =>
        new("@Email", SqlDbType.NVarChar, User.EmailMaxLength) { Value = email };
}
