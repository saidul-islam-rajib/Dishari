using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Platform.Gateway.SignIn;

internal static class TokenReading
{
    public const string SessionClaim = "sid";

    private const string AccessTokenType = "at+jwt";

    public static void AddTokenReading(this IServiceCollection services, GatewayOptions options, ServiceAddresses addresses)
    {
        var keys = new Uri(addresses.Find(options.KeysService), options.KeysPath);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(bearer =>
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
