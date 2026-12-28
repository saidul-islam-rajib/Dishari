using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed class CodeCheck(CodeRequestFinder requests, IPersonalData personalData, TimeProvider clock)
{
    public async Task<Result<CodeRequest>> CheckAsync(
        PhoneProof? phone,
        Guid requestId,
        string? entered,
        CancellationToken cancellationToken)
    {
        var found = await requests.FindAsync(phone, requestId, cancellationToken);

        if (!found.Succeeded)
        {
            return found;
        }

        var matches = CodeNumbers.AreEqual(personalData.Reveal(found.Value.CodeContent), entered);
        var check = found.Value.Check(matches, clock.GetUtcNow());
        return check.Succeeded ? found : Result.Failure<CodeRequest>(check.Errors);
    }
}
