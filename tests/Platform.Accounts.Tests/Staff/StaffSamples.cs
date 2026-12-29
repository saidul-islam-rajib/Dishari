using OtpNet;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Accounts.Tests.Running;
using Platform.Testing;

namespace Platform.Accounts.Tests.Staff;

internal static class StaffSamples
{
    public const string Password = "slow rickshaw 47";

    public static string CreateCode(this AccountsApp app, string secret) =>
        new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp(app.Clock.GetUtcNow().UtcDateTime);

    public static Task<HttpResponseMessage> SignInAsync(
        HttpClient client,
        string? number,
        string? code,
        string? password = Password,
        PhoneProof? phone = null) => Guest.ExchangeAsync(client, new Dictionary<string, string?>
        {
            ["grant_type"] = TokenRegistration.StaffGrant,
            ["number"] = number,
            ["password"] = password,
            ["code"] = code,
            ["phone_id"] = phone?.PhoneId.ToString(),
            ["phone_secret"] = phone?.Secret,
        });
}
