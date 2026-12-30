using System.Net.Http.Json;
using Platform.Testing;

namespace Platform.Payments.Tests.Running;

internal static class Asking
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<T> SeeAsync<T>(this HttpClient client, string path) =>
        await (await client.GetAsync(path, Token)).ReadAsync<T>();

    public static async Task<T> DoAsync<T>(this HttpClient client, string path, object command) =>
        await (await client.PostAsJsonAsync(path, command, Responses.Format, Token)).ReadAsync<T>();

    public static async Task<string[]> TryAsync(this HttpClient client, string path, object command)
    {
        using var response = await client.PostAsJsonAsync(path, command, Responses.Format, Token);
        return response.IsSuccessStatusCode ? [] : await response.ReadCodesAsync();
    }

    public static async Task<string[]> TrySeeAsync(this HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Token);
        return response.IsSuccessStatusCode ? [] : await response.ReadCodesAsync();
    }
}
