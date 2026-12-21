using System.Data;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Persistence;

internal static class UserMapper
{
    public static User Map(IDataRecord record) =>
        User.Restore(
            record.GetGuid(record.GetOrdinal("Id")),
            record.GetString(record.GetOrdinal("Email")),
            record.GetString(record.GetOrdinal("Name")),
            record.GetString(record.GetOrdinal("PasswordHash")));
}
