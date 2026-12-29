using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using Microsoft.IdentityModel.JsonWebTokens;
using Platform.Testing;

namespace Platform.Accounts.Tests.Running;

public sealed record Tokens(
    [property: JsonPropertyName("access_token")] string Access,
    [property: JsonPropertyName("refresh_token")] string Refresh,
    [property: JsonPropertyName("expires_in")] int ExpiresIn)
{
    public Guid Account => Read("sub");

    public Guid Session => Read("sid");

    public HttpClient Use(AccountsApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Access);
        return client;
    }

    private Guid Read(string claim) => Guid.Parse(new JsonWebToken(Access).GetClaim(claim).Value);
}

internal static class TokenResponses
{
    public static Task<Tokens> ReadTokensAsync(this HttpResponseMessage response) => response.ReadAsync<Tokens>();
}
