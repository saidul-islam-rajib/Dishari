using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Areas;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Prices;

namespace Platform.Rides.Application.Prices;

public sealed record PriceForTeam(Guid AreaId, string Kind, PriceDetails Details, BusyNow? Busy, int Version)
{
    internal static PriceForTeam Of(PriceRule rule) => new(rule.AreaId.Value, rule.Kind, rule.Details, rule.Busy, rule.Version);
}

public sealed record FixedPriceForTeam(
    Guid Id, string Name, string Kind, IReadOnlyList<Place> Area, IReadOnlyList<Place> Special, long Paisa, int Version)
{
    internal static FixedPriceForTeam Of(FixedPrice price) =>
        new(price.Id.Value, price.Name, price.Kind, price.Area, price.Special, price.Paisa, price.Version);
}

public sealed record PricesForTeam(IReadOnlyList<PriceForTeam> Prices, IReadOnlyList<FixedPriceForTeam> Fixed, int HighestBusyPercent);

public sealed record ListPrices : IQuery<PricesForTeam>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewPrices);
}

public sealed class ListPricesHandler(IPriceStore prices, ISettings settings) : IRequestHandler<ListPrices, PricesForTeam>
{
    public async Task<Result<PricesForTeam>> HandleAsync(ListPrices request, CancellationToken cancellationToken) =>
        new PricesForTeam(
            [.. (await prices.ListAsync(cancellationToken)).Select(PriceForTeam.Of)],
            [.. (await prices.ListFixedAsync(cancellationToken)).Select(FixedPriceForTeam.Of)],
            (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.HighestBusyPercent));
}

public sealed record SavePrice(Guid AreaId, string? Kind, PriceDetails? Details, int Version, string? Reason)
    : ICommand<PriceForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangePrices);

    public AuditSubject Audit => new("ride_prices.save", $"{AreaId}/{Kind}", Reason);
}

public sealed class SavePriceValidator : AbstractValidator<SavePrice>
{
    internal const long HighestPaisa = 10_000_000;
    private const int HighestPercent = 100;
    private const int LongestWait = 120;
    private const int MostRows = 100;
    private const int LongestName = 100;

    public SavePriceValidator(IRideKinds kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        RuleFor(request => request.Kind).Must(kind => kinds.All.Any(known => known.Key == kind))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Details).NotNull().WithErrorCode(RequestErrorCodes.Required);
        When(request => request.Details is not null, () =>
        {
            RuleFor(request => request.Details!)
                .Must(details => IsMoney(details.StartPaisa) && IsMoney(details.KilometrePaisa)
                    && IsMoney(details.MinutePaisa) && IsMoney(details.LeastPaisa)
                    && IsPercent(details.QuickPercent) && details.SaverPercent is >= 0 and < HighestPercent
                    && details.SaverWaitMinutes is >= 0 and <= LongestWait)
                .WithErrorCode(RequestErrorCodes.OutOfRange);
            RuleFor(request => request.Details!)
                .Must(details => details.StartPaisa + details.KilometrePaisa + details.MinutePaisa + details.LeastPaisa > 0)
                .WithErrorCode(RequestErrorCodes.Required);
            RuleFor(request => request.Details!)
                .Must(details => details.SaverPercent == 0 || details.SaverWaitMinutes > 0)
                .WithName("saverWaitMinutes").WithErrorCode(RequestErrorCodes.Required);
            RuleFor(request => request.Details!.BusyHours).Cascade(CascadeMode.Stop)
                .Must(hours => hours is { Count: <= MostRows }).WithErrorCode(RequestErrorCodes.TooLong)
                .Must(hours => hours.All(busy => busy?.Hours is not null && Enum.IsDefined(busy.Hours.Day) && busy.Percent > 0 && IsPercent(busy.Percent)))
                .WithErrorCode(RequestErrorCodes.OutOfRange);
            RuleFor(request => request.Details!.Extras).Cascade(CascadeMode.Stop)
                .Must(extras => extras is { Count: <= MostRows }).WithErrorCode(RequestErrorCodes.TooLong)
                .Must(extras => extras.All(extra => extra is { Name.Length: > 0 and <= LongestName, Place.IsReal: true, Paisa: > 0 and <= HighestPaisa }))
                .WithErrorCode(RequestErrorCodes.OutOfRange);
        });
    }

    private static bool IsMoney(long paisa) => paisa is >= 0 and <= HighestPaisa;

    private static bool IsPercent(int percent) => percent is >= 0 and <= HighestPercent;
}

public sealed class SavePriceHandler(IPriceStore prices, IAreaStore areas) : IRequestHandler<SavePrice, PriceForTeam>
{
    public async Task<Result<PriceForTeam>> HandleAsync(SavePrice request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var area = new RideAreaId(request.AreaId);
        var rule = await prices.FindAsync(area, request.Kind!, cancellationToken);

        if ((rule?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (rule is null)
        {
            if (await areas.FindAsync(area, cancellationToken) is null)
            {
                return new Error(AreaErrorCodes.Unknown, ErrorKind.NotFound, "areaId");
            }

            rule = new PriceRule(new PriceRuleId(Guid.CreateVersion7()), area, request.Kind!, request.Details!);
            prices.Add(rule);
        }
        else
        {
            rule.Change(request.Details!);
        }

        return PriceForTeam.Of(rule);
    }
}

public sealed record SetBusy(Guid AreaId, string? Kind, int Percent, BusyReason BusyReason, int Minutes, int Version, string? Reason)
    : ICommand<PriceForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RaisePrices);

    public AuditSubject Audit => new("ride_prices.busy", $"{AreaId}/{Kind}", Reason);
}

public sealed class SetBusyValidator : AbstractValidator<SetBusy>
{
    private const int MostMinutes = 720;

    public SetBusyValidator()
    {
        RuleFor(request => request.Kind).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Percent).GreaterThanOrEqualTo(0).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.BusyReason).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Minutes).InclusiveBetween(1, MostMinutes)
            .When(request => request.Percent > 0).WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class SetBusyHandler(IPriceStore prices, ISettings settings, TimeProvider clock) : IRequestHandler<SetBusy, PriceForTeam>
{
    public async Task<Result<PriceForTeam>> HandleAsync(SetBusy request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var highest = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.HighestBusyPercent);

        if (request.Percent > highest)
        {
            return new Error(
                PriceErrorCodes.BusyTooHigh, ErrorKind.Invalid, "percent", new Dictionary<string, object> { ["highest"] = highest });
        }

        var rule = await prices.FindAsync(new RideAreaId(request.AreaId), request.Kind!, cancellationToken);

        if (rule is null)
        {
            return new Error(PriceErrorCodes.UnknownRule, ErrorKind.NotFound, "areaId");
        }

        if (rule.Version != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        rule.SetBusy(request.Percent == 0
            ? null
            : new BusyNow(request.Percent, request.BusyReason, clock.GetUtcNow().AddMinutes(request.Minutes)));
        return PriceForTeam.Of(rule);
    }
}

public sealed record SaveFixedPrice(
    Guid Id, string? Name, string? Kind, IReadOnlyList<Place>? Area, IReadOnlyList<Place>? Special, long Paisa, int Version, string? Reason)
    : ICommand<FixedPriceForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangePrices);

    public AuditSubject Audit => new("ride_prices.save_fixed", Id.ToString(), Reason);

    internal FixedPriceDetails ToDetails() => new(Name!.Trim(), Kind!, Area!, Special!, Paisa);
}

public sealed class SaveFixedPriceValidator : AbstractValidator<SaveFixedPrice>
{
    private const int LongestName = 100;
    private const int WholeTaka = 100;

    public SaveFixedPriceValidator(IRideKinds kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestName).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Kind).Must(kind => kinds.All.Any(known => known.Key == kind))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Area).MustBeBorder();
        RuleFor(request => request.Special).MustBeBorder();
        RuleFor(request => request.Paisa).Must(paisa => paisa is > 0 and <= SavePriceValidator.HighestPaisa && paisa % WholeTaka == 0)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class SaveFixedPriceHandler(IPriceStore prices) : IRequestHandler<SaveFixedPrice, FixedPriceForTeam>
{
    public async Task<Result<FixedPriceForTeam>> HandleAsync(SaveFixedPrice request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new FixedPriceId(request.Id);
        var price = await prices.FindFixedAsync(id, cancellationToken);

        if ((price?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (price is null)
        {
            price = new FixedPrice(id, request.ToDetails());
            prices.Add(price);
        }
        else
        {
            price.Change(request.ToDetails());
        }

        return FixedPriceForTeam.Of(price);
    }
}

public sealed record RemoveFixedPrice(Guid Id, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangePrices);

    public AuditSubject Audit => new("ride_prices.remove_fixed", Id.ToString(), Reason);
}

public sealed class RemoveFixedPriceHandler(IPriceStore prices) : IRequestHandler<RemoveFixedPrice, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RemoveFixedPrice request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await prices.FindFixedAsync(new FixedPriceId(request.Id), cancellationToken) is not { } price)
        {
            return new Error(PriceErrorCodes.UnknownRule, ErrorKind.NotFound, "id");
        }

        prices.Remove(price);
        return Unit.Value;
    }
}
