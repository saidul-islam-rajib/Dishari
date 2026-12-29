using System.Net.Http.Headers;
using System.Text.Json;

namespace Platform.Deploy.Checks;

internal sealed record OpenTokens(string Access, string? Refresh, DateTimeOffset RenewAt)
{
    private const int ShareOfLife = 2;

    public static OpenTokens Read(string answer)
    {
        var tokens = JsonElement.Parse(answer);
        return new OpenTokens(
            tokens.GetProperty("access_token").GetString()!,
            tokens.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() : null,
            DateTimeOffset.UtcNow.AddSeconds(tokens.GetProperty("expires_in").GetDouble() / ShareOfLife));
    }
}

internal sealed class RenewingTokens(Uri exchange, OpenTokens first) : DelegatingHandler(new HttpClientHandler())
{
    private readonly SemaphoreSlim _turn = new(1);
    private OpenTokens _tokens = first;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await ReadAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _turn.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task<string> ReadAsync(CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken);

        try
        {
            if (_tokens.Refresh is { } refresh && DateTimeOffset.UtcNow >= _tokens.RenewAt)
            {
                using var renewal = new HttpRequestMessage(HttpMethod.Post, exchange)
                {
                    Content = new FormUrlEncodedContent(new Dictionary<string, string>
                    {
                        ["grant_type"] = "refresh_token",
                        ["refresh_token"] = refresh,
                    }),
                };
                using var answer = await base.SendAsync(renewal, cancellationToken);

                if (answer.IsSuccessStatusCode)
                {
                    _tokens = OpenTokens.Read(await answer.Content.ReadAsStringAsync(cancellationToken));
                }
            }

            return _tokens.Access;
        }
        finally
        {
            _turn.Release();
        }
    }
}
