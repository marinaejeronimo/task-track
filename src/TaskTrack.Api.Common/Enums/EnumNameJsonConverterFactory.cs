using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskTrack.Api.Common.Enums;

/// <summary>Reads and writes enums in JSON bodies as a single name.</summary>
internal sealed class EnumNameJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(EnumNameJsonConverter<>).MakeGenericType(typeToConvert))!;
}
