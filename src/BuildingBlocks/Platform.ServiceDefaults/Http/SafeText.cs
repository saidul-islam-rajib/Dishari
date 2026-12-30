using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Platform.ServiceDefaults.Http;

internal sealed class SafeTextConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException();
        }

        var text = reader.GetString();
        return SafeText.IsSafe(text) ? text : throw new JsonException();
    }

    public override string ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var name = reader.GetString()!;
        return SafeText.IsSafe(name) ? name : throw new JsonException();
    }

    public override void WriteAsPropertyName(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WritePropertyName(value);

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

internal static class SafeText
{
    private const char Nothing = '\0';

    public static bool IsSafe(string? text) => text?.Contains(Nothing, StringComparison.Ordinal) != true;

    public static void UseSafeQueries(this IApplicationBuilder app) => app.Use((HttpContext context, RequestDelegate next) =>
        context.Request.Query.All(field => IsSafe(field.Key) && field.Value.All(IsSafe))
            ? next(context)
            : throw new BadHttpRequestException(nameof(context.Request.Query)));
}
