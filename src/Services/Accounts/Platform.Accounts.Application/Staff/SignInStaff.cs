using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.Staff;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Staff;

public sealed record SignInStaff(PhoneProof? Phone, string? Number, string? Password, string? Code)
    : ICommand<OpenSession>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class SignInStaffHandler(
    StaffAccounts people,
    IStaffStore staff,
    PhoneGuard phones,
    IPasswords passwords,
    ISecondStep secondStep,
    IPersonalData personalData,
    ISettings settings,
    SessionKeeper keeper,
    TimeProvider clock) : IRequestHandler<SignInStaff, OpenSession>
{
    private static readonly Error _wrong = new(StaffErrorCodes.WrongSignIn, ErrorKind.Unauthenticated);

    public async Task<Result<OpenSession>> HandleAsync(SignInStaff request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PhoneId? phoneId = null;

        if (request.Phone is not null)
        {
            var phone = await phones.FindAsync(request.Phone, cancellationToken);

            if (!phone.Succeeded)
            {
                return Result.Failure<OpenSession>(phone.Errors);
            }

            phoneId = phone.Value.Id;
        }

        var account = await people.FindAsync(request.Number, cancellationToken);
        var member = account is null ? null : await staff.FindAsync(account.Id, cancellationToken);
        var now = clock.GetUtcNow();

        if (member?.IsLocked(now) == true)
        {
            return new Error(StaffErrorCodes.Locked, ErrorKind.Limited);
        }

        var rightPassword = passwords.Matches(member?.PasswordHash, request.Password ?? string.Empty);

        if (member is not { State: StaffState.Active })
        {
            return _wrong;
        }

        if (!rightPassword || !UseSecondStep(member, request.Code ?? string.Empty))
        {
            var values = await settings.ReadAsync(cancellationToken);
            var lockedFor = TimeSpan.FromMinutes(values.WholeNumber(AccountSettings.StaffLockMinutes));
            member.CountFailure(new SignInLimits(values.WholeNumber(AccountSettings.StaffTries), lockedFor), now);
            return _wrong;
        }

        member.SignedIn(now);
        return await keeper.StartAsync(member.AccountId, phoneId, twoSteps: true, cancellationToken);
    }

    private bool UseSecondStep(StaffMember member, string code) =>
        member.UseCodeStep(secondStep.FindStep(personalData.Reveal(member.SecondStepSecret), code))
        || member.UseSpareCode(code);
}
