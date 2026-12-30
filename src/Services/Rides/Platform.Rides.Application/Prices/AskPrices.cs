using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Routes;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Routes;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Prices;

public sealed record ChoiceView(
    string Key, string Kind, PriceLevel Level, IReadOnlyList<PricePart> Parts, long TotalPaisa, long CreditPaisa, long ToPayPaisa, int BusyPercent, BusyReason? BusyReason, int WaitMinutes, RoadUser User);

public sealed record QuoteView(
    Guid Id,
    DateTimeOffset ValidUntil,
    IReadOnlyList<Place> Stops,
    IReadOnlyList<QuoteRoutes> Routes,
    IReadOnlyList<ChoiceView> Choices,
    IReadOnlyList<ClosedKind> Closed,
    IReadOnlyList<CarriedPart> Fines)
{
    internal static QuoteView Of(Quote quote) => new(
        quote.Id.Value,
        quote.ValidUntil,
        quote.Content.Stops,
        quote.Content.Routes,
        [
            .. quote.Content.Choices.Select(choice => new ChoiceView(
                choice.Key,
                choice.Kind,
                choice.Level,
                choice.Price.Parts,
                choice.Price.Total(),
                quote.Content.Extras.Fit(choice.Price.Total()).CreditPaisa(),
                quote.Content.Extras.Fit(choice.Price.Total()).ToPay(choice.Price.Total()),
                choice.Price.BusyPercent,
                choice.Price.BusyReason,
                choice.WaitMinutes,
                choice.User)),
        ],
        quote.Content.Closed,
        quote.Content.Extras.Fines);
}

public sealed record AskPrices(Guid Id, IReadOnlyList<Place>? Stops) : ICommand<QuoteView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskPricesValidator : AbstractValidator<AskPrices>
{
    private const int FewestStops = 2;
    private const int MostStops = 25;

    public AskPricesValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Stops).Cascade(CascadeMode.Stop)
            .Must(stops => stops?.Count >= FewestStops).WithErrorCode(RequestErrorCodes.Required)
            .Must(stops => stops!.Count <= MostStops).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(stops => stops!.All(stop => stop?.IsReal == true)).WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class AskPricesHandler(IQuoteStore quotes, QuoteMaker maker, FineDesk fines, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<AskPrices, QuoteView>
{
    public async Task<Result<QuoteView>> HandleAsync(AskPrices request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        var id = new QuoteId(request.Id);
        await quotes.LockAsync(account, cancellationToken);

        if (await quotes.FindAsync(id, cancellationToken) is { } known)
        {
            return known.AccountId == account ? QuoteView.Of(known) : new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();

        if (request.Stops!.Count > values.WholeNumber(RideSettings.MostStops))
        {
            return new Error(RequestErrorCodes.TooLong, ErrorKind.Invalid, "stops");
        }

        if (await quotes.CountAsync(account, now.AddHours(-1), cancellationToken) >= values.WholeNumber(RideSettings.AsksAnHour))
        {
            return new Error(PriceErrorCodes.TooManyAsks, ErrorKind.Limited);
        }

        var content = await maker.MakeAsync([.. request.Stops.Select(stop => Place.Create(stop.Latitude, stop.Longitude))], cancellationToken);

        if (!content.Succeeded)
        {
            return Result.Failure<QuoteView>(content.Errors);
        }

        var quote = new Quote(id, account, content.Value with { Extras = await fines.OfferAsync(account, cancellationToken) }, now, now.AddMinutes(values.WholeNumber(RideSettings.QuoteMinutes)));
        quotes.Add(quote);
        return QuoteView.Of(quote);
    }
}

public sealed class QuoteMaker(
    IRideKinds kinds, RideDoor door, RouteFinder routes, IPriceStore prices, ISettings settings, LocalCalendar calendar, TimeProvider clock)
{
    private const string Fixed = "Fixed";

    public async Task<Result<QuoteContent>> MakeAsync(IReadOnlyList<Place> stops, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stops);
        var doors = await door.LookAsync(kinds.All.Select(kind => kind.Key), stops[0], cancellationToken);
        var rules = await FindRulesAsync(doors, cancellationToken);
        var open = kinds.All.Where(kind => rules.ContainsKey(kind.Key)).ToList();
        List<QuoteRoutes> found = [];

        foreach (var user in open.Select(kind => kind.User).Distinct())
        {
            var ways = await routes.FindAsync(stops, user, cancellationToken);

            if (!ways.Succeeded)
            {
                return Result.Failure<QuoteContent>(ways.Errors);
            }

            found.Add(new QuoteRoutes(user, ways.Value));
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var moment = new PriceMoment(
            TimeZoneInfo.ConvertTime(now, calendar.Zone).DateTime,
            now,
            values.WholeNumber(RideSettings.HighestBusyPercent),
            values.WholeNumber(RideSettings.ExtraReach));
        var fixedPrices = stops.Count == 2 ? await prices.ListFixedAsync(cancellationToken) : [];
        var fee = values.WholeNumber(RideSettings.FeePercent);
        return new QuoteContent(
            stops,
            found,
            [.. open.SelectMany(kind => PriceKind(kind, rules[kind.Key], found.First(one => one.User == kind.User).Ways[0], moment, fixedPrices, stops, fee))],
            [.. kinds.All.Where(kind => !rules.ContainsKey(kind.Key)).Select(kind => Close(kind.Key, doors[kind.Key]))]);
    }

    private async Task<Dictionary<string, PriceRule>> FindRulesAsync(
        IReadOnlyDictionary<string, Door> doors, CancellationToken cancellationToken)
    {
        Dictionary<string, PriceRule> rules = [];

        foreach (var (kind, here) in doors.Where(one => one.Value.IsOpen))
        {
            if (await prices.FindAsync(here.Area!.Id, kind, cancellationToken) is { } rule)
            {
                rules[kind] = rule;
            }
        }

        return rules;
    }

    private static IEnumerable<QuoteChoice> PriceKind(
        RideKind kind, PriceRule rule, Route route, PriceMoment moment, IReadOnlyList<FixedPrice> fixedPrices, IReadOnlyList<Place> stops, int fee)
    {
        foreach (var level in Enum.GetValues<PriceLevel>().Where(rule.Offers))
        {
            var wait = level == PriceLevel.Saver ? rule.Details.SaverWaitMinutes : 0;
            yield return Choose(level.ToString(), level, rule.Count(route, level, moment), wait);
        }

        if (fixedPrices.Where(price => price.Fits(kind.Key, stops[0], stops[^1])).MinBy(price => price.Paisa) is { } known)
        {
            yield return Choose(Fixed, PriceLevel.Normal, known.ToPrice(), 0);
        }

        QuoteChoice Choose(string name, PriceLevel level, Price price, int wait) =>
            new($"{kind.Key}.{name}", kind.Key, level, rule.AreaId.Value, price, price.Fee(fee), wait, kind.User);
    }

    private static ClosedKind Close(string kind, Door door) =>
        new(kind, (door.IsOpen ? DoorState.NotHere : door.State).ToString(), door.OpensAt, door.Note);
}
