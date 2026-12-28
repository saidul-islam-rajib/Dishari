using System.Net.Http.Json;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Tests.Running;

internal static class Responses
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(AccountsApp.Format, TestContext.Current.CancellationToken))!;
    }

    public static async Task<string[]> ReadCodesAsync(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<ErrorResponse>(
            AccountsApp.Format, TestContext.Current.CancellationToken);
        return [.. body!.Errors.Select(error => error.Code)];
    }
}
