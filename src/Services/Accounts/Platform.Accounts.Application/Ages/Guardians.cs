using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Ages;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Ages;

public sealed record AcceptGuardian(PhoneProof? Phone, Guid RequestId, string? Code) : ICommand<AgeView>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AcceptGuardianHandler(
    CodeCheck codes,
    IAgeStore ages,
    IAccountStore accounts,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<AcceptGuardian, AgeView>
{
    public async Task<Result<AgeView>> HandleAsync(AcceptGuardian request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow();
        var accountId = new AccountId(user.AccountId!.Value);

        if (await ages.FindAsync(accountId, cancellationToken) is not { } age || !age.IsMinor(now))
        {
            var years = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.AdultYears);
            return new Error(
                AgeErrorCodes.NoGuardianNeeded,
                ErrorKind.Conflict,
                details: new Dictionary<string, object> { ["years"] = years });
        }

        var code = await codes.CheckAsync(
            request.Phone, request.RequestId, request.Code, CodePurpose.Guardian, ContactKind.Number, cancellationToken);

        if (!code.Succeeded)
        {
            return Result.Failure<AgeView>(code.Errors);
        }

        var guardian = await accounts.FindByNumberAsync(code.Value.ContactIndex, cancellationToken);

        if (guardian?.Id == accountId)
        {
            return new Error(AgeErrorCodes.OwnNumber, ErrorKind.Invalid, "number");
        }

        if (guardian is not null && (await ages.FindAsync(guardian.Id, cancellationToken))?.IsMinor(now) == true)
        {
            return new Error(AgeErrorCodes.GuardianTooYoung, ErrorKind.Invalid, "number");
        }

        code.Value.Use(now);
        age.AcceptGuardian(code.Value.Contact, identifiers.Next(), now);
        return AgeView.Of(age, now);
    }
}

public sealed record ChildView(Guid AccountId, string? Name, DateTimeOffset AgreedAt) : IPersonRecord;

public sealed record ListChildren : IQuery<IReadOnlyList<ChildView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListChildrenHandler(IAgeStore ages, IAccountStore accounts, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ListChildren, IReadOnlyList<ChildView>>
{
    public async Task<Result<IReadOnlyList<ChildView>>> HandleAsync(ListChildren request, CancellationToken cancellationToken)
    {
        var guardian = await accounts.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken);
        var now = clock.GetUtcNow();
        var children = guardian?.NumberIndex is { } index
            ? (await ages.ListChildrenAsync(index, cancellationToken)).Where(child => child.IsMinor(now)).ToArray()
            : [];
        var names = await accounts.ReadNamesAsync([.. children.Select(child => child.Id)], cancellationToken);
        return Result.Success<IReadOnlyList<ChildView>>(
            [.. children.Select(child => new ChildView(child.Id.Value, names.GetValueOrDefault(child.Id), child.GuardianAgreedAt!.Value))]);
    }
}

public sealed record StopBeingGuardian(Guid AccountId) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StopBeingGuardianHandler(
    IAgeStore ages,
    IAccountStore accounts,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<StopBeingGuardian, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StopBeingGuardian request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var guardian = await accounts.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken);
        var child = await ages.FindAsync(new AccountId(request.AccountId), cancellationToken);

        if (guardian?.NumberIndex is not { } number
            || child?.GuardianIndex is not { } known
            || !number.AsSpan().SequenceEqual(known))
        {
            return new Error(AgeErrorCodes.UnknownChild, ErrorKind.NotFound, "accountId");
        }

        child.LoseGuardian(identifiers.Next(), clock.GetUtcNow());
        return Unit.Value;
    }
}
