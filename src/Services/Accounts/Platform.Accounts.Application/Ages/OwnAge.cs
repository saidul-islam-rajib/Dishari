using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Ages;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Ages;

public sealed record AgeView(bool Stated, bool NeedsGuardian, DateTimeOffset? AdultAt, DateTimeOffset? GuardianAgreedAt)
{
    internal static AgeView Of(AccountAge? age, DateTimeOffset now) => age?.IsMinor(now) == true
        ? new AgeView(Stated: true, age.GuardianAgreedAt is null, age.AdultAt, age.GuardianAgreedAt)
        : new AgeView(age is not null, NeedsGuardian: false, null, null);
}

public sealed record ReadOwnAge : IQuery<AgeView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnAgeHandler(IAgeStore ages, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ReadOwnAge, AgeView>
{
    public async Task<Result<AgeView>> HandleAsync(ReadOwnAge request, CancellationToken cancellationToken) =>
        AgeView.Of(await ages.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken), clock.GetUtcNow());
}

public sealed record StateAge(DateOnly BirthDate) : ICommand<AgeView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StateAgeHandler(
    IAgeStore ages,
    IAccountStore accounts,
    LocalCalendar calendar,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<StateAge, AgeView>
{
    private const int LongestLife = 120;

    public async Task<Result<AgeView>> HandleAsync(StateAge request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var accountId = new AccountId(user.AccountId!.Value);
        var today = clock.GetDate(calendar.Zone);

        if (request.BirthDate >= today || request.BirthDate < today.AddYears(-LongestLife))
        {
            return new Error(AgeErrorCodes.WrongDate, ErrorKind.Invalid, "birthDate");
        }

        if (await ages.FindAsync(accountId, cancellationToken) is not null)
        {
            return new Error(AgeErrorCodes.AlreadyStated, ErrorKind.Conflict, "birthDate");
        }

        if ((await accounts.FindAsync(accountId, cancellationToken))?.NumberIndex is null)
        {
            return new Error(AgeErrorCodes.NumberNeeded, ErrorKind.Conflict, "number");
        }

        var years = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.AdultYears);
        var now = clock.GetUtcNow();
        var age = AccountAge.State(
            accountId, Birthday.After(request.BirthDate, years).GetStart(calendar.Zone), identifiers.Next(), now);
        ages.Add(age);
        return AgeView.Of(age, now);
    }
}
