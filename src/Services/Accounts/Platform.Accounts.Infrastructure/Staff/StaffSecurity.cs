using Microsoft.AspNetCore.Identity;
using OtpNet;
using Platform.Accounts.Application.Messages;
using Platform.Accounts.Application.Staff;

namespace Platform.Accounts.Infrastructure.Staff;

internal sealed class Passwords : IPasswords
{
    private static readonly object _person = new();

    private readonly PasswordHasher<object> _hasher = new();
    private readonly string _nobody;

    public Passwords() => _nobody = _hasher.HashPassword(_person, StaffSecrets.CreateInvitation());

    public string Hash(string password) => _hasher.HashPassword(_person, password);

    public bool Matches(string? hash, string password) =>
        _hasher.VerifyHashedPassword(_person, hash ?? _nobody, password) != PasswordVerificationResult.Failed
        && hash is not null;
}

internal sealed class SecondStep(TimeProvider clock, IBrand brand) : ISecondStep
{
    private const int SecretBytes = 20;
    private const int NeighbourSteps = 1;

    public string CreateSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(SecretBytes));

    public long? FindStep(string secret, string code) =>
        new Totp(Base32Encoding.ToBytes(secret)).VerifyTotp(
            clock.GetUtcNow().UtcDateTime,
            code,
            out var step,
            new VerificationWindow(previous: NeighbourSteps, future: NeighbourSteps))
                ? step
                : null;

    public string CreateAddress(string secret, string person) =>
        new OtpUri(OtpType.Totp, secret, person, brand.Name).ToString();
}
