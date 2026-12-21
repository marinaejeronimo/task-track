using System.Data;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Persistence;

internal static class TaskMapper
{
    public static TaskItem Map(IDataRecord record)
    {
        var description = record.GetOrdinal("Description");
        var dueDate = record.GetOrdinal("DueDate");

        return TaskItem.Restore(
            record.GetGuid(record.GetOrdinal("Id")),
            record.GetGuid(record.GetOrdinal("UserId")),
            record.GetString(record.GetOrdinal("Title")),
            record.IsDBNull(description) ? null : record.GetString(description),
            record.IsDBNull(dueDate) ? null : DateOnly.FromDateTime(record.GetDateTime(dueDate)),
            (TaskItemStatus)record.GetByte(record.GetOrdinal("Status")));
    }
}
