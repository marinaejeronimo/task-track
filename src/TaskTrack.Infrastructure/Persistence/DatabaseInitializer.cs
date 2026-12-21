using System.Data;
using System.Reflection;
using Microsoft.Data.SqlClient;
using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Persistence;

/// <summary>Creates the database, runs the embedded SQL scripts in order and seeds the demo user.</summary>
internal sealed class DatabaseInitializer(
    SqlConnectionFactory connectionFactory, IUserRepository users, IPasswordHasher passwordHasher) : IDatabaseInitializer
{
    private const string CreateDatabaseScript = "000_create_database.sql";
    private const int LockTimeoutMilliseconds = 60_000;

    // Public demo credentials documented in CLAUDE.md, not a secret.
    private const string DemoEmail = "demo@tasktrack.dev";
    private const string DemoName = "Demo User";
    private const string DemoPassword = "Demo@123";

    private static readonly Assembly ScriptsAssembly = typeof(DatabaseInitializer).Assembly;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.CreateForMaster();
        await connection.OpenAsync(cancellationToken);

        // Both APIs may start at the same time; the lock lasts until this connection closes.
        await AcquireLockAsync(connection, cancellationToken);

        await RunScriptAsync(connection, CreateDatabaseScript, cancellationToken);
        await connection.ChangeDatabaseAsync(connectionFactory.DatabaseName, cancellationToken);
        foreach (var script in GetSchemaScripts())
        {
            await RunScriptAsync(connection, script, cancellationToken);
        }

        await SeedDemoUserAsync(cancellationToken);
    }

    private static async Task AcquireLockAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("sys.sp_getapplock", connection)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = (LockTimeoutMilliseconds / 1000) + 10,
        };
        command.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = "TaskTrack.Initialize" });
        command.Parameters.Add(new SqlParameter("@LockMode", SqlDbType.VarChar, 32) { Value = "Exclusive" });
        command.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.VarChar, 32) { Value = "Session" });
        command.Parameters.Add(new SqlParameter("@LockTimeout", SqlDbType.Int) { Value = LockTimeoutMilliseconds });
        var returnValue = new SqlParameter("@ReturnValue", SqlDbType.Int) { Direction = ParameterDirection.ReturnValue };
        command.Parameters.Add(returnValue);

        await command.ExecuteNonQueryAsync(cancellationToken);

        if ((int)returnValue.Value < 0)
        {
            throw new InvalidOperationException("Could not acquire the database initialization lock.");
        }
    }

    private static IEnumerable<string> GetSchemaScripts() =>
        ScriptsAssembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".sql", StringComparison.Ordinal) && name != CreateDatabaseScript)
            .Order(StringComparer.Ordinal);

    private static async Task RunScriptAsync(
        SqlConnection connection, string scriptName, CancellationToken cancellationToken)
    {
        await using var stream = ScriptsAssembly.GetManifestResourceStream(scriptName)
            ?? throw new InvalidOperationException($"Embedded SQL script '{scriptName}' was not found.");
        using var reader = new StreamReader(stream);
        await using var command = new SqlCommand(await reader.ReadToEndAsync(cancellationToken), connection);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task SeedDemoUserAsync(CancellationToken cancellationToken)
    {
        if (await users.GetByEmailAsync(DemoEmail, cancellationToken) is not null)
        {
            return;
        }

        var demoUser = User.Create(DemoEmail, DemoName, passwordHasher.Hash(DemoPassword)).Value;
        var saved = await users.AddAsync(demoUser, cancellationToken);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException($"Could not seed the demo user: {saved.Error.Code}.");
        }
    }
}
