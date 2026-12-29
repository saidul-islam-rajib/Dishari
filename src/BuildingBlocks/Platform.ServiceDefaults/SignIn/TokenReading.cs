using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Platform.ServiceDefaults.Configuration;

namespace Platform.ServiceDefaults.SignIn;

public sealed class TokenKeyOptions
{
    public const string Section = "TokenKeys";

    [Required]
    public string Service { get; set; } = string.Empty;

    [Required]
    public string Path { get; set; } = string.Empty;
}

public static class ServiceAddresses
{
    public static Uri FindService(this IConfiguration configuration, string service)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return Uri.TryCreate(configuration[$"services:{service}:http:0"], UriKind.Absolute, out var address)
            ? address
            : throw new InvalidOperationException($"The address services:{service}:http:0 is missing.");
    }
}

public static class TokenReading
{
    private const string AccessTokenType = "at+jwt";

    public static WebApplicationBuilder AddTokenReading(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = builder.Services.AddValidated<TokenKeyOptions>(builder.Configuration, TokenKeyOptions.Section);
        var keys = new Uri(builder.Configuration.FindService(options.Service), options.Path);

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(bearer =>
        {
            bearer.MapInboundClaims = false;
            bearer.TokenValidationParameters.ValidateAudience = false;
            bearer.TokenValidationParameters.ValidateIssuer = false;
            bearer.TokenValidationParameters.ValidTypes = [AccessTokenType];
            bearer.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                keys.ToString(),
                new KeyRetriever(),
                new HttpDocumentRetriever { RequireHttps = false });
            bearer.Events = new JwtBearerEvents
            {
                OnAuthenticationFailed = context =>
                {
                    context.NoResult();
                    return Task.CompletedTask;
                },
            };
        });
        return builder;
    }

    private sealed class KeyRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
    {
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
            string address,
            IDocumentRetriever retriever,
            CancellationToken cancel)
        {
            var configuration = new OpenIdConnectConfiguration();

            foreach (var key in new JsonWebKeySet(await retriever.GetDocumentAsync(address, cancel)).GetSigningKeys())
            {
                configuration.SigningKeys.Add(key);
            }

            return configuration;
        }
    }
}
