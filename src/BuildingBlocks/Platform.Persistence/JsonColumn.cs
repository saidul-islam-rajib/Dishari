using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Platform.Persistence;

public static class JsonColumn
{
    private const string ColumnType = "jsonb";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static PropertyBuilder<TValue> HasJson<TValue>(this PropertyBuilder<TValue> property)
        where TValue : class
    {
        ArgumentNullException.ThrowIfNull(property);

        return property.HasColumnType(ColumnType).HasConversion(
            value => Write(value),
            text => Read<TValue>(text),
            new ValueComparer<TValue>(
                (left, right) => Write(left) == Write(right),
                value => StringComparer.Ordinal.GetHashCode(Write(value)),
                value => Read<TValue>(Write(value))));
    }

    private static string Write<TValue>(TValue value) => JsonSerializer.Serialize(value, _format);

    private static TValue Read<TValue>(string text) => JsonSerializer.Deserialize<TValue>(text, _format)!;
}
