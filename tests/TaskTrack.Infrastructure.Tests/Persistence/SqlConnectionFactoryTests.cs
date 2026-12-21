using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using TaskTrack.Infrastructure.Persistence;

namespace TaskTrack.Infrastructure.Tests.Persistence;

public class SqlConnectionFactoryTests
{
    private const string ConnectionString = "Server=db.local;Database=TaskTrack;Integrated Security=true";

    [Fact]
    public void Create_ConfiguredConnectionString_ReturnsConnectionToThatDatabase()
    {
        using var connection = CreateFactory(ConnectionString).Create();

        Assert.Equal("db.local", connection.DataSource);
        Assert.Equal("TaskTrack", connection.Database);
    }

    [Fact]
    public void CreateForMaster_ConfiguredConnectionString_ReturnsConnectionToMasterOnSameServer()
    {
        using var connection = CreateFactory(ConnectionString).CreateForMaster();

        Assert.Equal("db.local", connection.DataSource);
        Assert.Equal("master", connection.Database);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Constructor_MissingConnectionString_ThrowsInvalidOperationException(string? connectionString)
    {
        Assert.Throws<InvalidOperationException>(() => CreateFactory(connectionString));
    }

    private static SqlConnectionFactory CreateFactory(string? connectionString) =>
        new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TaskTrack"] = connectionString,
            })
            .Build());
}
