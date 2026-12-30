using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Company;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Application.Ways;
using Platform.Payments.Domain.Charges;

namespace Platform.Payments.Application.Charges;

public sealed record WayView(string Key, string Icon, bool CanSave);

public sealed record ChargeView(
    string Kind,
    Guid OrderId,
    long Paisa,
    ChargeState State,
    DateTimeOffset LastMoment,
    bool IsWaiting,
    string? Way,
    DateTimeOffset? EndedAt,
    IReadOnlyList<WayView> Ways)
{
    public Uri? Page { get; init; }
}

public sealed class OpenWays(IPayWays ways, CompanyDesk company, ISettings settings)
{
    public async Task<IReadOnlyList<PayWay>> ListAsync(CancellationToken cancellationToken)
    {
        if (!await company.IsReadyAsync(cancellationToken))
        {
            return [];
        }

        var on = (await settings.ReadAsync(cancellationToken)).List(PaymentsSettings.WaysOn);
        return [.. ways.All.Where(way => way.Pays && !way.ByHand && on.Contains(way.Key))];
    }
}

public sealed class OwnChargeRoom(IChargeStore charges, OpenWays ways, ICurrentUser user, TimeProvider clock)
{
    public Guid AccountId => user.AccountId!.Value;

    public async Task<ChargeView> ShowAsync(Charge charge, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(charge);
        var isWaiting = charge.State == ChargeState.Open
            && (await charges.ListTriesAsync(charge.Id, cancellationToken)).Any(attempt => attempt.State == TryState.Waiting);
        var open = charge.CanBePaid(clock.GetUtcNow()) && !isWaiting ? await ways.ListAsync(cancellationToken) : [];
        return new ChargeView(
            charge.Kind,
            charge.OrderId,
            charge.Paisa,
            charge.State,
            charge.LastMoment,
            isWaiting,
            charge.Way,
            charge.EndedAt,
            [.. open.Select(way => new WayView(way.Key, way.Icon, way.CanSave))]);
    }
}

public sealed record ReadCharge(string Kind, Guid OrderId) : IQuery<ChargeView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadChargeHandler(IChargeStore charges, OwnChargeRoom room) : IRequestHandler<ReadCharge, ChargeView>
{
    public async Task<Result<ChargeView>> HandleAsync(ReadCharge request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await charges.FindAsync(request.Kind, request.OrderId, room.AccountId, cancellationToken) is { } charge
            ? await room.ShowAsync(charge, cancellationToken)
            : new Error(ChargeErrorCodes.Unknown, ErrorKind.NotFound);
    }
}

public sealed record LookAtCharge(string Kind, Guid OrderId) : IQuery<ChargeView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class LookAtChargeHandler(IChargeStore charges, ChargeAsker asker, OwnChargeRoom room)
    : IRequestHandler<LookAtCharge, ChargeView>
{
    public async Task<Result<ChargeView>> HandleAsync(LookAtCharge request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await charges.FindAsync(request.Kind, request.OrderId, room.AccountId, cancellationToken) is not { } charge)
        {
            return new Error(ChargeErrorCodes.Unknown, ErrorKind.NotFound);
        }

        var open = (await charges.ListTriesAsync(charge.Id, cancellationToken))
            .Where(attempt => attempt.State is TryState.Started or TryState.Waiting).Select(attempt => attempt.Id).ToArray();

        foreach (var id in open)
        {
            await asker.HearAsync(id, cancellationToken);
        }

        return await room.ShowAsync(
            (await charges.FindAsync(request.Kind, request.OrderId, room.AccountId, cancellationToken))!, cancellationToken);
    }
}

public sealed record PayCharge(string? Kind, Guid OrderId, string? Way) : ICommand<ChargeView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class PayChargeValidator : AbstractValidator<PayCharge>
{
    public PayChargeValidator()
    {
        RuleFor(request => request.Kind).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Way).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class PayChargeHandler(
    IChargeStore charges,
    OwnChargeRoom room,
    OpenWays ways,
    IPaymentCompany company,
    IPauses pauses,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<PayCharge, ChargeView>
{
    public async Task<Result<ChargeView>> HandleAsync(PayCharge request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow();

        if (await charges.TakeAsync(request.Kind!, request.OrderId, room.AccountId, cancellationToken) is not { } charge)
        {
            return new Error(ChargeErrorCodes.Unknown, ErrorKind.NotFound);
        }

        if (!charge.CanBePaid(now))
        {
            return new Error(ChargeErrorCodes.Closed, ErrorKind.Conflict);
        }

        if ((await ways.ListAsync(cancellationToken)).FirstOrDefault(way => way.Key == request.Way) is not { } way)
        {
            return new Error(ChargeErrorCodes.WayOff, ErrorKind.Conflict, "way");
        }

        var tries = await charges.ListTriesAsync(charge.Id, cancellationToken);

        if (tries.Any(attempt => attempt.State == TryState.Waiting))
        {
            return new Error(ChargeErrorCodes.Waiting, ErrorKind.Conflict);
        }

        if (tries.Count >= (await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.MostTries))
        {
            return new Error(ChargeErrorCodes.TooManyTries, ErrorKind.Limited);
        }

        var started = new ChargeTry(new ChargeTryId(identifiers.Next()), charge.Id, way.Key, now, now + pauses.After(0));

        try
        {
            var page = await company.StartAsync(
                new MoneyIn(started.Id.Value, charge.Paisa, way.Key, KeepsCard: false, SavedCard: null), cancellationToken);
            charges.Add(started);
            return await room.ShowAsync(charge, cancellationToken) with { Page = page };
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return new Error(ChargeErrorCodes.CompanySilent, ErrorKind.Unavailable);
        }
    }
}
