using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>Accepts number|string|null and returns a string (or null).</summary>
internal sealed class FlexibleStringConverter : JsonConverter<string?>
{
    public override string? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    ) =>
        reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => reader.TryGetInt64(out var i)
                ? i.ToString(CultureInfo.InvariantCulture)
                : reader.GetDouble().ToString(CultureInfo.InvariantCulture),
            JsonTokenType.Null => null,
            _ => JsonSerializer.Deserialize<object?>(ref reader, options)?.ToString(),
        };

    public override void Write(
        Utf8JsonWriter writer,
        string? value,
        JsonSerializerOptions options
    ) => writer.WriteStringValue(value);
}
