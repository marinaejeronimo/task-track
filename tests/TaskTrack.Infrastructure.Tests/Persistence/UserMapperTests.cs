using System.Data;
using TaskTrack.Infrastructure.Persistence;

namespace TaskTrack.Infrastructure.Tests.Persistence;

public class UserMapperTests
{
    private static readonly Guid Id = Guid.Parse("7a1f3c52-94b7-4f0e-8d5e-0f6f5f0a1b2c");

    [Fact]
    public void Map_UserRow_ReturnsUserWithColumnValues()
    {
        using var reader = CreateReader("Id", "Email", "Name", "PasswordHash");

        var user = UserMapper.Map(reader);

        Assert.Equal(Id, user.Id);
        Assert.Equal("jane@example.com", user.Email);
        Assert.Equal("Jane Doe", user.Name);
        Assert.Equal("stored-hash", user.PasswordHash);
    }

    [Fact]
    public void Map_ColumnsInDifferentOrder_ReturnsSameUser()
    {
        using var reader = CreateReader("PasswordHash", "Name", "Id", "Email");

        var user = UserMapper.Map(reader);

        Assert.Equal(Id, user.Id);
        Assert.Equal("jane@example.com", user.Email);
        Assert.Equal("Jane Doe", user.Name);
        Assert.Equal("stored-hash", user.PasswordHash);
    }

    // SqlDataReader is sealed and needs a server; DataTableReader implements the same IDataRecord.
    private static DataTableReader CreateReader(params string[] columns)
    {
        var values = new Dictionary<string, object>
        {
            ["Id"] = Id,
            ["Email"] = "jane@example.com",
            ["Name"] = "Jane Doe",
            ["PasswordHash"] = "stored-hash",
        };

        var table = new DataTable();
        foreach (var column in columns)
        {
            table.Columns.Add(column, values[column].GetType());
        }

        table.Rows.Add(columns.Select(column => values[column]).ToArray());

        var reader = table.CreateDataReader();
        reader.Read();
        return reader;
    }
}
