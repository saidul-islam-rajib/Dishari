using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed class CodeCheck(CodeRequestFinder requests, IPersonalData personalData, TimeProvider clock)
{
    public Task<Result<CodeRequest>> CheckAsync(
        PhoneProof? phone,
        Guid requestId,
        string? entered,
        CancellationToken cancellationToken) =>
        CheckAsync(phone, requestId, entered, CodePurpose.OwnNumber, ContactKind.Number, cancellationToken);

    public Task<Result<CodeRequest>> CheckAnyContactAsync(
        PhoneProof? phone,
        Guid requestId,
        string? entered,
        CancellationToken cancellationToken) =>
        CheckAsync(phone, requestId, entered, CodePurpose.OwnNumber, kind: null, cancellationToken);

    public async Task<Result<CodeRequest>> CheckAsync(
        PhoneProof? phone,
        Guid requestId,
        string? entered,
        CodePurpose purpose,
        ContactKind? kind,
        CancellationToken cancellationToken)
    {
        var found = await requests.FindAsync(phone, requestId, cancellationToken);

        if (!found.Succeeded)
        {
            return found;
        }

        if (found.Value.Purpose != purpose || (kind ?? found.Value.Kind) != found.Value.Kind)
        {
            return new Error(CodeErrorCodes.UnknownRequest, ErrorKind.NotFound, "requestId");
        }

        var now = clock.GetUtcNow();
        var matches = found.Value.IsOpen(now)
            && CodeNumbers.AreEqual(personalData.Reveal(found.Value.CodeContent), entered);
        var check = found.Value.Check(matches, now);
        return check.Succeeded ? found : Result.Failure<CodeRequest>(check.Errors);
    }
}
