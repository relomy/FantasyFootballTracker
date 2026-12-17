using System.Text.Json;
using System.Text.Json.Serialization;

namespace FantasyFootball.Application.Dtos;

/// <summary>
/// A decoration value that is either known or unknown with a reason (docs/adr/0004), never a read
/// negative. Wire: <c>{"state":"known","value":...}</c> or <c>{"state":"unknown","reason":"..."}</c>;
/// reasons are camelCase enum names, as the API serializes enums.
/// </summary>
[JsonConverter(typeof(CheckedJsonConverterFactory))]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1000:Do not declare static members on generic types",
    Justification = "Checked<T, TReason>.Of(...) reads as the value it builds; a non-generic helper would need both type arguments spelled out."
)]
public abstract record Checked<T, TReason>
    where TReason : struct, Enum
{
    private Checked() { }

    public static Checked<T, TReason> Of(T value) => new Known(value);

    public static Checked<T, TReason> Unknown(TReason reason) => new UnknownCase(reason);

    public sealed record Known(T Value) : Checked<T, TReason>;

    public sealed record UnknownCase(TReason Reason) : Checked<T, TReason>;
}

internal sealed class CheckedJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType
        && typeToConvert.GetGenericTypeDefinition() == typeof(Checked<,>);

    public override JsonConverter CreateConverter(
        Type typeToConvert,
        JsonSerializerOptions options
    ) =>
        (JsonConverter)
            Activator.CreateInstance(
                typeof(CheckedJsonConverter<,>).MakeGenericType(typeToConvert.GetGenericArguments())
            )!;
}

internal sealed class CheckedJsonConverter<T, TReason> : JsonConverter<Checked<T, TReason>>
    where TReason : struct, Enum
{
    public override Checked<T, TReason>? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        if (root.GetProperty("state").GetString() == "known")
            return Checked<T, TReason>.Of(root.GetProperty("value").Deserialize<T>(options)!);
        return Checked<T, TReason>.Unknown(
            Enum.Parse<TReason>(root.GetProperty("reason").GetString()!, true)
        );
    }

    public override void Write(
        Utf8JsonWriter writer,
        Checked<T, TReason> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartObject();
        switch (value)
        {
            case Checked<T, TReason>.Known known:
                writer.WriteString("state", "known");
                writer.WritePropertyName("value");
                JsonSerializer.Serialize(writer, known.Value, options);
                break;
            case Checked<T, TReason>.UnknownCase unknown:
                writer.WriteString("state", "unknown");
                writer.WritePropertyName("reason");
                writer.WriteStringValue(
                    JsonNamingPolicy.CamelCase.ConvertName(unknown.Reason.ToString())
                );
                break;
        }
        writer.WriteEndObject();
    }
}
