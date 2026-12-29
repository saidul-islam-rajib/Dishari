using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.ServiceDefaults.Http;

namespace Platform.Testing;

public static class Responses
{
    public static JsonSerializerOptions Format { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);

        return response.IsSuccessStatusCode
            ? (await response.Content.ReadFromJsonAsync<T>(Format))!
            : throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
    }

    public static async Task<string[]> ReadCodesAsync(this HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadFromJsonAsync<ErrorResponse>(Format);
        return [.. body!.Errors.Select(error => error.Code)];
    }
}
