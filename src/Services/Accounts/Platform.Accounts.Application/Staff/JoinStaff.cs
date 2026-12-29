using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Staff;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Staff;

public sealed record SecondStepSetup(string Name, string Secret, string Address);

public sealed record ReadInvitation(string? Token) : ICommand<SecondStepSetup>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed record SpareCodes(IReadOnlyList<string> Codes);

public sealed record JoinStaff(string? Token, string? Password, string? Code) : ICommand<SpareCodes>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class InvitationFinder(IStaffStore staff, TimeProvider clock)
{
    public async Task<Result<StaffMember>> FindAsync(string? token, CancellationToken cancellationToken)
    {
        var member = string.IsNullOrEmpty(token)
            ? null
            : await staff.FindByInvitationAsync(SecretHash.Of(token), cancellationToken);

        return member?.AcceptsInvitation(clock.GetUtcNow()) == true
            ? member
            : new Error(StaffErrorCodes.WrongInvitation, ErrorKind.NotFound, "token");
    }
}

public sealed class ReadInvitationHandler(
    InvitationFinder invitations,
    IAccountStore accounts,
    ISecondStep secondStep,
    IPersonalData personalData) : IRequestHandler<ReadInvitation, SecondStepSetup>
{
    public async Task<Result<SecondStepSetup>> HandleAsync(ReadInvitation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var member = await invitations.FindAsync(request.Token, cancellationToken);

        if (!member.Succeeded)
        {
            return Result.Failure<SecondStepSetup>(member.Errors);
        }

        var account = await accounts.FindAsync(member.Value.AccountId, cancellationToken);
        var secret = personalData.Reveal(member.Value.SecondStepSecret);
        return new SecondStepSetup(account!.Name, secret, secondStep.CreateAddress(secret, account.Name));
    }
}

public sealed class JoinStaffHandler(
    InvitationFinder invitations,
    ISecondStep secondStep,
    IPasswords passwords,
    IPersonalData personalData) : IRequestHandler<JoinStaff, SpareCodes>
{
    public async Task<Result<SpareCodes>> HandleAsync(JoinStaff request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var member = await invitations.FindAsync(request.Token, cancellationToken);

        if (!member.Succeeded)
        {
            return Result.Failure<SpareCodes>(member.Errors);
        }

        if (!PasswordRules.Accepts(request.Password))
        {
            return new Error(
                StaffErrorCodes.WrongPassword,
                ErrorKind.Invalid,
                "password",
                new Dictionary<string, object> { ["minimum"] = PasswordRules.MinimumLength });
        }

        var secret = personalData.Reveal(member.Value.SecondStepSecret);

        if (secondStep.FindStep(secret, request.Code ?? string.Empty) is not { } step)
        {
            return new Error(StaffErrorCodes.WrongSecondStep, ErrorKind.Invalid, "code");
        }

        var spareCodes = StaffSecrets.CreateSpareCodes();
        member.Value.Activate(passwords.Hash(request.Password!), spareCodes, step);
        return new SpareCodes(spareCodes);
    }
}
