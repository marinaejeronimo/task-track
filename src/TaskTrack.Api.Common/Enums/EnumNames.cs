namespace TaskTrack.Api.Common.Enums;

/// <summary>
/// Reads an enum value from exactly one of its names, ignoring case. <see cref="Enum.Parse(Type, string)"/> also
/// accepts numbers and lists such as "Todo,Done", which it combines into a different value.
/// </summary>
internal static class EnumNames
{
    public static object? Find(Type enumType, string? text)
    {
        var name = Enum.GetNames(enumType)
            .FirstOrDefault(name => string.Equals(name, text, StringComparison.OrdinalIgnoreCase));

        return name is null ? null : Enum.Parse(enumType, name);
    }
}
