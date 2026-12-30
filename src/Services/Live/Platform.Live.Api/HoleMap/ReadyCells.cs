using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Live.Application.HoleMap;

namespace Platform.Live.Api.HoleMap;

public sealed class ReadyCells : JsonConverter<MapCellCopy>
{
    private readonly ConditionalWeakTable<MapCellCopy, byte[]> _ready = [];
    private volatile JsonSerializerOptions? _plain;

    public override MapCellCopy? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<MapCellCopy>(ref reader, PlainOf(options));

    public override void Write(Utf8JsonWriter writer, MapCellCopy value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteRawValue(
            _ready.GetValue(value, cell => JsonSerializer.SerializeToUtf8Bytes(cell, PlainOf(options))),
            skipInputValidation: true);
    }

    private JsonSerializerOptions PlainOf(JsonSerializerOptions options)
    {
        if (_plain is { } known)
        {
            return known;
        }

        var plain = new JsonSerializerOptions(options);
        plain.Converters.Remove(this);
        return _plain = plain;
    }
}
