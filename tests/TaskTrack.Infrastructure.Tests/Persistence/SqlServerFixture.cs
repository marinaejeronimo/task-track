using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Persistence;
using TaskTrack.Infrastructure.Security;
using Testcontainers.MsSql;

namespace TaskTrack.Infrastructure.Tests.Persistence;

/// <summary>One SQL Server container, with the schema already created, shared by all integration tests.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    internal SqlConnectionFactory ConnectionFactory { get; private set; } = null!;

    internal PasswordHasherAdapter PasswordHasher { get; } = new(new PasswordHasher<User>());

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "TaskTrack",
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TaskTrack"] = connectionString.ConnectionString,
            })
            .Build();
        ConnectionFactory = new SqlConnectionFactory(configuration);

        // Two at once, as happens when both APIs start together.
        await Task.WhenAll(
            CreateInitializer().InitializeAsync(CancellationToken.None),
            CreateInitializer().InitializeAsync(CancellationToken.None));
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    internal UserRepository CreateRepository() => new(ConnectionFactory);

    internal DatabaseInitializer CreateInitializer() => new(ConnectionFactory, CreateRepository(), PasswordHasher);
}
