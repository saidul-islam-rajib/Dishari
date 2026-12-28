using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Validation.AspNetCore;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Accounts.Infrastructure.Sessions;

public static class TokenRegistration
{
    public const string TokenPath = "connect/token";
    public const string PhoneCodeGrant = "phone_code";
    public const string StaffGrant = "staff";

    internal static void AddTokens(this IHostApplicationBuilder builder)
    {
        var options = builder.Services.AddValidated<TokenOptions>(builder.Configuration, TokenOptions.Section);

        builder.Services.AddOpenIddict()
            .AddCore(core => core.UseEntityFrameworkCore().UseDbContext<AccountsContext>())
            .AddServer(server =>
            {
                server.SetIssuer(options.Issuer!);
                server.SetTokenEndpointUris(TokenPath);
                server.AllowRefreshTokenFlow().AllowCustomFlow(PhoneCodeGrant).AllowCustomFlow(StaffGrant);
                server.AcceptAnonymousClients();
                server.DisableAccessTokenEncryption();
                server.SetRefreshTokenReuseLeeway(options.ReuseLeeway);
                server.AddEventHandler(RememberSession.Descriptor);
                server.AddEventHandler(CloseSessionOnMisuse.Descriptor);
                AddKeys(server, options);
                server.UseAspNetCore().EnableTokenEndpointPassthrough().DisableTransportSecurityRequirement();
            })
            .AddValidation(validation =>
            {
                validation.UseLocalServer();
                validation.UseAspNetCore();
            });

        builder.Services.AddSingleton<TokenCleaning>();
        builder.Services.AddHostedService(services => services.GetRequiredService<TokenCleaning>());
        builder.Services.AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
    }

    private static void AddKeys(OpenIddictServerBuilder server, TokenOptions options)
    {
        foreach (var key in options.SigningKeys)
        {
            server.AddSigningKey(new ECDsaSecurityKey(TokenOptions.ReadSigningKey(key)));
        }

        foreach (var key in options.EncryptionKeys)
        {
            server.AddEncryptionKey(new SymmetricSecurityKey(Convert.FromBase64String(key)));
        }
    }
}
