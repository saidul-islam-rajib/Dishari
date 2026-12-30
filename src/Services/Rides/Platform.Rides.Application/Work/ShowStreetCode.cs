using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Offers;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Work;

public sealed record ShownStreetCode(string Code, DateTimeOffset GoodUntil);

public sealed record ShowStreetCode : ICommand<ShownStreetCode>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ShowStreetCodeHandler(IWorkStore riders, IOfferStore offers, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ShowStreetCode, ShownStreetCode>
{
    public async Task<Result<ShownStreetCode>> HandleAsync(ShowStreetCode request, CancellationToken cancellationToken)
    {
        var account = user.AccountId!.Value;
        await riders.LockAsync(account, cancellationToken);

        if ((await offers.ListFreeAsync([account], cancellationToken)).Count == 0)
        {
            return new Error(WorkErrorCodes.NotFree, ErrorKind.Conflict);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var code = CodeNumbers.Create(values.WholeNumber(RideSettings.StreetCodeDigits));
        var until = now.AddMinutes(values.WholeNumber(RideSettings.StreetCodeMinutes));

        if (await riders.FindStreetCodeAsync(account, cancellationToken) is { } known)
        {
            known.Renew(code, until);
        }
        else
        {
            riders.Add(new StreetCode(new StreetCodeId(account), code, until));
        }

        return new ShownStreetCode(code, until);
    }
}
