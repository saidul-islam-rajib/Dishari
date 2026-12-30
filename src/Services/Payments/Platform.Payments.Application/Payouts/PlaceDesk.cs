using System.Text.Json;
using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Leaving;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Application.Ways;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Payouts;

namespace Platform.Payments.Application.Payouts;

public sealed record PlaceView(Guid Id, string Way, string LastDigits, DateTimeOffset AddedAt, DateTimeOffset UsableAt);

public sealed record OwnPlaces(PlaceView? InUse, PlaceView? Waiting, PlaceEnd? LastEnding);

public interface IPlaceStore
{
    Task<IReadOnlyList<PayoutPlace>> ListLivingAsync(Guid accountId, CancellationToken cancellationToken);

    Task<PayoutPlace?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<PayoutPlace?> FindLastEndedAsync(Guid accountId, CancellationToken cancellationToken);

    Task DropAllAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(PayoutPlace place);
}

public sealed class PlaceDesk(IPlaceStore places, IPersonalData personalData, TimeProvider clock)
{
    public async Task<PayoutPlace?> FindInUseAsync(Guid accountId, CancellationToken cancellationToken) =>
        InUse(await places.ListLivingAsync(accountId, cancellationToken));

    public async Task<PayoutPlace?> TakeInUseAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var living = await places.ListLivingAsync(accountId, cancellationToken);
        var used = InUse(living);

        foreach (var old in living.Where(place => place != used && place.IsUsable(clock.GetUtcNow())))
        {
            old.End(PlaceEnd.Replaced, clock.GetUtcNow());
        }

        return used;
    }

    public async Task<bool> HasWaitingAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await places.ListLivingAsync(accountId, cancellationToken)).Count > 0;

    public Receiver ReadReceiver(PayoutPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        return JsonSerializer.Deserialize<Receiver>(personalData.Reveal(place.Content))!;
    }

    public async Task EndAsync(Guid id, PlaceEnd reason, CancellationToken cancellationToken) =>
        (await places.FindAsync(id, cancellationToken))?.End(reason, clock.GetUtcNow());

    public async Task<OwnPlaces> ShowAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var living = await places.ListLivingAsync(accountId, cancellationToken);
        var used = InUse(living);
        var waiting = living.Where(place => !place.IsUsable(clock.GetUtcNow())).MaxBy(place => place.AddedAt);
        var ended = living.Count == 0 ? await places.FindLastEndedAsync(accountId, cancellationToken) : null;
        return new OwnPlaces(ToView(used), ToView(waiting), ended?.Ending);
    }

    private static PlaceView? ToView(PayoutPlace? place) => place is null
        ? null
        : new PlaceView(place.Id.Value, place.Way, place.LastDigits, place.AddedAt, place.UsableAt);

    private PayoutPlace? InUse(IReadOnlyList<PayoutPlace> living) =>
        living.Where(place => place.IsUsable(clock.GetUtcNow())).MaxBy(place => place.AddedAt);
}

public sealed record AddPayoutPlace(string? Way, string? Number, string? Holder, IReadOnlyDictionary<string, string>? Fields)
    : ICommand<OwnPlaces>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AddPayoutPlaceValidator : AbstractValidator<AddPayoutPlace>
{
    public const int LongestText = 120;

    public AddPayoutPlaceValidator(IPayWays ways)
    {
        RuleFor(request => request.Holder).NeedsText(LongestText);
        RuleFor(request => request.Way)
            .Must(way => ways.Find(way) is { Receives: true }).WithErrorCode(PayoutErrorCodes.UnknownWay)
            .DependentRules(() =>
            {
                RuleFor(request => request.Number)
                    .Must((request, number) => ways.IsNumber(ways.Find(request.Way)!, number))
                    .WithErrorCode(RequestErrorCodes.WrongFormat);
                RuleFor(request => request.Fields)
                    .Must((request, fields) => ways.Find(request.Way)!.Fields.All(field =>
                        fields?.GetValueOrDefault(field) is { Length: > 0 and <= LongestText } text && !string.IsNullOrWhiteSpace(text)))
                    .WithErrorCode(RequestErrorCodes.Required);
            });
    }
}

public sealed class AddPayoutPlaceHandler(
    IPlaceStore places,
    ILeavingStore leaving,
    PlaceDesk desk,
    MoneyBook book,
    IPayWays ways,
    IPersonalData personalData,
    ISettings settings,
    ICurrentUser user,
    IEventPublisher publisher,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<AddPayoutPlace, OwnPlaces>
{
    private const int ShownDigits = 4;

    public async Task<Result<OwnPlaces>> HandleAsync(AddPayoutPlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        await book.LockAsync(account, cancellationToken);

        if (await leaving.FindAsync(account, cancellationToken) is not null)
        {
            return new Error(PayoutErrorCodes.AccountClosed, ErrorKind.Conflict);
        }

        var now = clock.GetUtcNow();
        var fields = ways.Find(request.Way)!.Fields.ToDictionary(field => field, field => request.Fields![field].Trim());
        var receiver = new Receiver(request.Way!, request.Number!, request.Holder!.Trim(), fields);
        var content = JsonSerializer.Serialize(receiver);
        var index = personalData.Index(content);
        var living = await places.ListLivingAsync(account, cancellationToken);

        if (living.Any(place => place.NumberIndex.AsSpan().SequenceEqual(index)))
        {
            return await desk.ShowAsync(account, cancellationToken);
        }

        foreach (var waiting in living.Where(place => !place.IsUsable(now)))
        {
            waiting.End(PlaceEnd.Replaced, now);
        }

        var hours = (await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.PlaceWaitHours);
        var added = new PayoutPlace(
            new PayoutPlaceId(identifiers.Next()),
            account,
            request.Way!,
            personalData.Protect(content),
            index,
            request.Number![^ShownDigits..],
            now,
            now.AddHours(hours));
        places.Add(added);
        await publisher.PublishAsync(
            new PayoutPlaceAdded(account, added.Way, added.LastDigits, now, added.UsableAt), account.ToString());
        return await desk.ShowAsync(account, cancellationToken);
    }
}

public sealed record RemovePayoutPlace(Guid Id) : ICommand<OwnPlaces>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RemovePayoutPlaceHandler(
    IPlaceStore places, PlaceDesk desk, MoneyBook book, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RemovePayoutPlace, OwnPlaces>
{
    public async Task<Result<OwnPlaces>> HandleAsync(RemovePayoutPlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        await book.LockAsync(account, cancellationToken);
        await desk.TakeInUseAsync(account, cancellationToken);

        if (await places.FindAsync(request.Id, cancellationToken) is not { EndedAt: null } place || place.AccountId != account)
        {
            return new Error(PayoutErrorCodes.UnknownPlace, ErrorKind.NotFound);
        }

        place.End(PlaceEnd.Removed, clock.GetUtcNow());
        return await desk.ShowAsync(account, cancellationToken);
    }
}
