using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.Staff;
using Platform.Application;
using Platform.Contacts;
using Platform.Domain;

namespace Platform.Accounts.Application.Staff;

public sealed record StaffSetup(byte[]? OwnerCodeHash, string OwnerRoleName);

public sealed record SetUpFirstOwner(string? SetupCode, string? Name, string? Number) : ICommand<Invitation>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class SetUpFirstOwnerHandler(
    StaffSetup setup,
    StaffAccounts people,
    StaffInviter inviter,
    IStaffStore staff,
    IRoleStore roles,
    IAuditTrail audit,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<SetUpFirstOwner, Invitation>
{
    private const string Action = "staff.first_owner";

    public async Task<Result<Invitation>> HandleAsync(SetUpFirstOwner request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (setup.OwnerCodeHash is null || !SecretHash.Matches(setup.OwnerCodeHash, request.SetupCode))
        {
            return new Error(StaffErrorCodes.WrongSetupCode, ErrorKind.Forbidden, "setupCode");
        }

        var ownerRole = (await roles.ListAsync(cancellationToken)).SingleOrDefault(role => role.IsOwner);

        if (ownerRole is not null)
        {
            return await InviteAgainAsync(ownerRole, request.Number, cancellationToken);
        }

        var account = await people.FindOrOpenAsync(request.Number, request.Name, cancellationToken);

        if (!account.Succeeded)
        {
            return Result.Failure<Invitation>(account.Errors);
        }

        var now = clock.GetUtcNow();
        var owner = Role.CreateOwner(new RoleId(identifiers.Next()), RoleName.Create(setup.OwnerRoleName).Value);
        roles.Add(owner);
        roles.Add(owner.Give(account.Value.Id, now));
        var by = account.Value.Id.Value;
        await audit.AddAsync(new AuditRecord(identifiers.Next(), now, by, Action, by.ToString(), null, []), cancellationToken);
        return await inviter.InviteAsync(account.Value.Id, known: null, cancellationToken);
    }

    private async Task<Result<Invitation>> InviteAgainAsync(
        Role ownerRole,
        string? number,
        CancellationToken cancellationToken)
    {
        var account = await people.FindAsync(number, cancellationToken);

        return ownerRole.People == 1
            && account is not null
            && await roles.FindGrantAsync(ownerRole.Id, account.Id, cancellationToken) is not null
            && await staff.FindAsync(account.Id, cancellationToken) is { State: StaffState.Invited, PasswordHash: null } member
                ? await inviter.InviteAsync(account.Id, member, cancellationToken)
                : new Error(StaffErrorCodes.OwnerExists, ErrorKind.Conflict);
    }
}

public sealed class StaffAccounts(
    IAccountStore accounts,
    IPhoneNumberReader numbers,
    IPersonalData personalData,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public async Task<Account?> FindAsync(string? givenNumber, CancellationToken cancellationToken)
    {
        var number = await ReadAsync(givenNumber, cancellationToken);
        return number.Succeeded
            ? await accounts.FindByNumberAsync(personalData.Index(number.Value.Value), cancellationToken)
            : null;
    }

    public async Task<Result<Account>> FindOrOpenAsync(
        string? givenNumber,
        string? givenName,
        CancellationToken cancellationToken)
    {
        var number = await ReadAsync(givenNumber, cancellationToken);
        var name = PersonName.Create(givenName);

        if (!number.Succeeded || !name.Succeeded)
        {
            return Result.Failure<Account>([.. name.Errors, .. number.Errors]);
        }

        var protectedNumber = personalData.Protect(number.Value);

        if (await accounts.FindByNumberAsync(protectedNumber.Index, cancellationToken) is { } known)
        {
            return known;
        }

        var account = Account.Open(new AccountId(identifiers.Next()), name.Value, protectedNumber, clock.GetUtcNow());
        accounts.Add(account);
        return account;
    }

    private async Task<Result<PhoneNumber>> ReadAsync(string? number, CancellationToken cancellationToken) =>
        numbers.Read(number, (await settings.ReadAsync(cancellationToken)).List(AccountSettings.Countries));
}
