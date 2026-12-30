using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Moves;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Application.Moves;

public sealed record SendSuddenMove(Guid Id, MoveKind Kind, PlaceInput? Place, int? Direction, DateTimeOffset? Hour) : ICommand<Unit>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class SendSuddenMoveValidator : AbstractValidator<SendSuddenMove>
{
    public SendSuddenMoveValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Kind).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Hour).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Direction).InclusiveBetween(0, Compass.FullCircle - 1)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Place).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Place!.Latitude).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(request => request.Place is not null);
        RuleFor(request => request.Place!.Longitude).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(request => request.Place is not null);
    }
}

public sealed class MoveRules(IMoveStore moves, SenderCheck senders, DangerChecks checks, ReportLimits limits)
{
    private static readonly TimeSpan _window = TimeSpan.FromHours(24);

    public async Task<Result<Unit>> CheckAsync(
        Guid rider, SuddenSpot spot, DateTimeOffset hour, DateTimeOffset now, int aDay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spot);
        var allowed = (await senders.ReadStandingAsync(rider, cancellationToken)).CheckReports();

        if (allowed.Succeeded)
        {
            Error[] errors = [.. checks.CheckPlace(spot.Place).Errors, .. limits.CheckTime(hour, now, "hour").Errors];
            allowed = errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
        }

        if (!allowed.Succeeded)
        {
            return allowed;
        }

        return await moves.CountAsync(rider, now - _window, cancellationToken) < aDay
            ? Unit.Value
            : new Error(
                MoveErrorCodes.TooMany,
                ErrorKind.Limited,
                details: new Dictionary<string, object> { ["limit"] = aDay });
    }
}

public sealed class SendSuddenMoveHandler(
    IMoveStore moves,
    IReportStore reports,
    MoveRules rules,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<SendSuddenMove, Unit>
{
    public async Task<Result<Unit>> HandleAsync(SendSuddenMove request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rider = user.AccountId!.Value;
        var now = clock.GetUtcNow();
        var values = await settings.ReadAsync(cancellationToken);
        var spot = new SuddenSpot(request.Place!.Latitude!.Value, request.Place.Longitude!.Value, request.Direction);
        var hour = DateTimeOffset.FromUnixTimeSeconds(request.Hour!.Value.ToUnixTimeSeconds());
        var id = new SuddenMoveId(request.Id);
        await reports.WaitForTurnAsync(rider, cancellationToken);

        if (await moves.IsKnownAsync(id, cancellationToken))
        {
            return Unit.Value;
        }

        var allowed = await rules.CheckAsync(
            rider, spot, hour, now, values.WholeNumber(EvidenceSettings.MovesADay), cancellationToken);

        if (!allowed.Succeeded)
        {
            return allowed;
        }

        var metres = values.WholeNumber(EvidenceSettings.MoveJoinMetres);
        var box = PlaceBox.Around(spot.Place, metres);
        await reports.WaitForPlaceAsync(box, cancellationToken);

        if ((await reports.ListOpenHolesAsync(box, cancellationToken)).Any(hole => hole.Spot.MetresTo(spot.Place) <= metres))
        {
            return Unit.Value;
        }

        var restsSince = now.AddDays(-values.WholeNumber(EvidenceSettings.MoveRestDays));
        var place = (await moves.ListPlacesAsync(box, restsSince, cancellationToken))
            .Where(known => known.IsSameAs(spot, metres))
            .MinBy(known => known.Spot.MetresTo(spot.Place));

        if (place is null)
        {
            place = new SuddenPlace(new SuddenPlaceId(identifiers.Next()), spot);
            moves.Add(place);
        }

        var riders = await moves.ListRidersAsync(place.Id, cancellationToken);
        var move = new SuddenMove(id, rider, place.Id, request.Kind, hour, now);
        moves.Add(move);
        place.Take(move, riders.Union([rider]).Count(), values.WholeNumber(EvidenceSettings.MoveRidersNeeded));
        return Unit.Value;
    }
}
