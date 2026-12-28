using Platform.Accounts.Domain.Phones;
using Platform.Domain;

namespace Platform.Accounts.Application.Phones;

public sealed record PhoneProof(Guid PhoneId, string? Secret);

public sealed class PhoneGuard(IPhoneStore phones)
{
    public async Task<Result<Phone>> FindAsync(PhoneProof? proof, CancellationToken cancellationToken)
    {
        var phone = proof is null || proof.PhoneId == Guid.Empty
            ? null
            : await phones.FindAsync(new PhoneId(proof.PhoneId), cancellationToken);

        return phone?.Recognises(proof!.Secret) == true
            ? phone
            : new Error(PhoneErrorCodes.NotRecognised, ErrorKind.Unauthenticated, "phone");
    }
}
