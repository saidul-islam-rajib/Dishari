using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Platform.ServiceDefaults.Http;

namespace Platform.Gateway.Tests;

internal sealed class SampleService : IAsyncDisposable
{
    private const string Tag = "\"settings\"";

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private WebApplication? _app;

    public Dictionary<string, string> Settings { get; } = [];

    public string Address { get; private set; } = "http://127.0.0.1:0";

    public bool AreKeysOff { get; set; }

    public int PeopleSent { get; private set; }

    public int SettingReads { get; private set; }

    public int UnchangedReads { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(Address);
        _app = builder.Build();
        _app.MapGet("/settings", (HttpContext context) =>
        {
            SettingReads++;
            var tag = $"\"{string.Join(',', Settings.Values)}{Tag.Trim('"')}\"";

            if (context.Request.Headers.IfNoneMatch == tag)
            {
                UnchangedReads++;
                return Results.StatusCode(StatusCodes.Status304NotModified);
            }

            context.Response.Headers.ETag = tag;
            context.Response.Headers.CacheControl = "no-cache";
            return Results.Ok(Settings);
        });
        _app.MapGet("/.well-known/jwks", () => AreKeysOff
            ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
            : Results.Json(new { keys = new[] { CreatePublicKey() } }));
        _app.MapGet("/health/ready", () => "inside");
        _app.MapGet("/address", (HttpContext context) => context.Request.Headers["X-Forwarded-For"].ToString());
        _app.MapGet("/slow", async (CancellationToken token) => await Task.Delay(TimeSpan.FromMinutes(1), token));
        _app.MapGet("/refused", () => Results.StatusCode(StatusCodes.Status502BadGateway));
        _app.MapPost("/echo", RepeatAsync);
        _app.MapPost("/uploads", RepeatAsync);
        _app.MapGet("/people/{count:int}", (int count, HttpContext context) =>
        {
            PeopleSent += count;
            context.Response.Headers[ResultResponses.PeopleHeader] = $"{count}";
            return Results.Ok(Enumerable.Repeat("person", count));
        });
        _app.MapGet("/hello", () => "hello");
        await _app.StartAsync(cancellationToken);
        Address = _app.Urls.Single();
    }

    public async Task StopAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
            _app = null;
        }
    }

    public string CreateToken(string session, ECDsa? key = null, TimeSpan? age = null, string type = "at+jwt", string? account = null)
    {
        var now = DateTime.UtcNow - (age ?? TimeSpan.Zero);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            TokenType = type,
            IssuedAt = now,
            Expires = now.AddMinutes(10),
            Claims = new Dictionary<string, object> { ["sid"] = session, ["sub"] = account ?? session },
            SigningCredentials = new SigningCredentials(new ECDsaSecurityKey(key ?? _key), SecurityAlgorithms.EcdsaSha256),
        });
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _key.Dispose();
    }

    private object CreatePublicKey()
    {
        var point = _key.ExportParameters(includePrivateParameters: false).Q;
        return new
        {
            kty = "EC",
            use = "sig",
            alg = "ES256",
            crv = "P-256",
            x = Base64UrlEncoder.Encode(point.X),
            y = Base64UrlEncoder.Encode(point.Y),
        };
    }

    private static async Task<string> RepeatAsync(HttpRequest request)
    {
        using var reader = new StreamReader(request.Body);
        return await reader.ReadToEndAsync();
    }
}
