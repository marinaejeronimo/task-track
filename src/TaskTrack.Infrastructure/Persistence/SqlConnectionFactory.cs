using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace TaskTrack.Infrastructure.Persistence;

internal sealed class SqlConnectionFactory
{
    public const string ConnectionStringName = "TaskTrack";

    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is missing from the configuration.");
        }

        _connectionString = connectionString;
    }

    public string DatabaseName => new SqlConnectionStringBuilder(_connectionString).InitialCatalog;

    public SqlConnection Create() => new(_connectionString);

    /// <summary>
    /// Connects to the same server before the application database exists. Not pooled, so closing it
    /// really ends the session and releases any session lock.
    /// </summary>
    public SqlConnection CreateForMaster() =>
        new(new SqlConnectionStringBuilder(_connectionString)
        {
            InitialCatalog = "master",
            Pooling = false,
        }.ConnectionString);
}
