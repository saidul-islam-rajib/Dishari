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

    public static async Task<string[]> ReadCodesAsync(this HttpResponseMessage response) =>
        [.. (await response.ReadErrorsAsync()).Errors.Select(error => error.Code)];

    public static async Task<string?[]> ReadFieldsAsync(this HttpResponseMessage response) =>
        [.. (await response.ReadErrorsAsync()).Errors.Select(error => error.Field)];

    private static async Task<ErrorResponse> ReadErrorsAsync(this HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Format))!;
    }
}
