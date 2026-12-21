using System.Data;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Persistence;

namespace TaskTrack.Infrastructure.Tests.Persistence;

public class TaskMapperTests
{
    private static readonly Guid Id = Guid.Parse("7a1f3c52-94b7-4f0e-8d5e-0f6f5f0a1b2c");
    private static readonly Guid UserId = Guid.Parse("6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11");

    [Fact]
    public void Map_TaskRow_ReturnsTaskWithColumnValues()
    {
        using var reader = CreateReader("Id", "UserId", "Title", "Description", "DueDate", "Status");

        AssertMapped(TaskMapper.Map(reader));
    }

    [Fact]
    public void Map_ColumnsInDifferentOrder_ReturnsSameTask()
    {
        using var reader = CreateReader("Status", "DueDate", "Description", "Title", "UserId", "Id");

        AssertMapped(TaskMapper.Map(reader));
    }

    [Fact]
    public void Map_NullDescriptionAndDueDate_ReturnsTaskWithoutThem()
    {
        using var reader = CreateReader(
            CreateRow(description: DBNull.Value, dueDate: DBNull.Value),
            "Id", "UserId", "Title", "Description", "DueDate", "Status");

        var task = TaskMapper.Map(reader);

        Assert.Null(task.Description);
        Assert.Null(task.DueDate);
    }

    // These numbers are stored in the database, so changing them would corrupt existing tasks.
    [Theory]
    [InlineData(0, TaskItemStatus.Todo)]
    [InlineData(1, TaskItemStatus.InProgress)]
    [InlineData(2, TaskItemStatus.Done)]
    public void Map_StoredStatus_ReturnsMatchingStatus(byte stored, TaskItemStatus expected)
    {
        using var reader = CreateReader(
            CreateRow(status: stored),
            "Id", "UserId", "Title", "Description", "DueDate", "Status");

        Assert.Equal(expected, TaskMapper.Map(reader).Status);
    }

    private static void AssertMapped(TaskItem task)
    {
        Assert.Equal(Id, task.Id);
        Assert.Equal(UserId, task.UserId);
        Assert.Equal("Write report", task.Title);
        Assert.Equal("Quarterly numbers", task.Description);
        Assert.Equal(new DateOnly(2026, 3, 10), task.DueDate);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
    }

    private static Dictionary<string, object> CreateRow(
        object? description = null, object? dueDate = null, byte status = 1) => new()
        {
            ["Id"] = Id,
            ["UserId"] = UserId,
            ["Title"] = "Write report",
            ["Description"] = description ?? "Quarterly numbers",
            ["DueDate"] = dueDate ?? new DateTime(2026, 3, 10),
            ["Status"] = status,
        };

    private static DataTableReader CreateReader(params string[] columns) => CreateReader(CreateRow(), columns);

    // SqlDataReader is sealed and needs a server; DataTableReader implements the same IDataRecord.
    private static DataTableReader CreateReader(Dictionary<string, object> row, params string[] columns)
    {
        var columnTypes = CreateRow();
        var table = new DataTable();
        foreach (var column in columns)
        {
            table.Columns.Add(column, columnTypes[column].GetType());
        }

        table.Rows.Add(columns.Select(column => row[column]).ToArray());

        var reader = table.CreateDataReader();
        reader.Read();
        return reader;
    }
}
