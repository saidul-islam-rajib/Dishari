using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Fines;

public sealed record TeamFine(
    Guid Id,
    Guid AccountId,
    Guid TripId,
    TripPerson Person,
    long Paisa,
    DateTimeOffset GivenAt,
    FineState State,
    string? Words,
    ShownQuestion? Question,
    bool IsLate,
    CancelReason? Reason,
    FineCause? Cause,
    TripPerson? CancelledBy,
    int Version);

public sealed class FineWriter(IFineStore store, IPersonalData personalData, TimeProvider clock)
{
    public async Task<TeamFine> ShowAsync(Fine fine, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fine);
        var record = await store.FindRecordAsync(fine.Id.Value, cancellationToken);
        return new TeamFine(
            fine.Id.Value,
            fine.AccountId,
            fine.TripId,
            fine.Person,
            fine.Paisa,
            fine.GivenAt,
            fine.State,
            fine.Question is { } question ? personalData.Reveal(question.WordsContent) : null,
            FineViews.Show(fine.Question),
            fine.IsQuestioned() && clock.GetUtcNow() > fine.Question!.AnswerBy,
            record?.Reason,
            record?.Cause,
            record?.By,
            fine.Version);
    }

    public async Task<IReadOnlyList<TeamFine>> ShowAsync(IReadOnlyList<Fine> fines, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fines);
        List<TeamFine> shown = [];

        foreach (var fine in fines)
        {
            shown.Add(await ShowAsync(fine, cancellationToken));
        }

        return shown;
    }
}

public sealed record ListFines(Guid? AccountId) : IQuery<IReadOnlyList<TeamFine>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideFines);
}

public sealed class ListFinesHandler(IFineStore store, FineWriter writer) : IRequestHandler<ListFines, IReadOnlyList<TeamFine>>
{
    public async Task<Result<IReadOnlyList<TeamFine>>> HandleAsync(ListFines request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var fines = request.AccountId is { } account
            ? await store.ListAsync(account, cancellationToken)
            : await store.ListQuestionedAsync(cancellationToken);
        return Result.Success(await writer.ShowAsync(fines, cancellationToken));
    }
}

public sealed record AnswerFine(Guid Id, bool WasRight, string? Answer, int Version) : ICommand<TeamFine>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideFines);

    public AuditSubject Audit => new(WasRight ? "fines.keep" : "fines.remove", Id.ToString(), Answer);
}

public sealed class AnswerFineValidator : AbstractValidator<AnswerFine>
{
    public AnswerFineValidator() => RuleFor(request => request.Answer).Cascade(CascadeMode.Stop)
        .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(QuestionFineValidator.LongestWords).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class AnswerFineHandler(
    IFineStore store, ITripStore trips, FineDesk desk, FineWriter writer, IChangeSignals signals, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<AnswerFine, TeamFine>
{
    public async Task<Result<TeamFine>> HandleAsync(AnswerFine request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await store.FindAsync(request.Id, cancellationToken) is not { } fine)
        {
            return new Error(FineErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (user.AccountId == fine.AccountId)
        {
            return new Error(FineErrorCodes.OwnCase, ErrorKind.Forbidden);
        }

        if (fine.Version != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (request.WasRight && !fine.IsQuestioned())
        {
            return new Error(FineErrorCodes.NotAsked, ErrorKind.Conflict);
        }

        var carrier = fine.State == FineState.OnTrip ? await trips.FindAsync(new TripId(fine.CarriedBy!.Value), cancellationToken) : null;

        if (fine.IsQuestioned())
        {
            fine.Answer(request.WasRight, request.Answer!.Trim(), clock.GetUtcNow());
        }

        if (!request.WasRight)
        {
            await desk.RemoveAsync(fine, carrier, cancellationToken);
        }

        await signals.TellAsync(fine.AccountId, cancellationToken);
        return await writer.ShowAsync(fine, cancellationToken);
    }
}

public sealed record TeamCancel(
    Guid Id,
    Guid TripId,
    Guid CustomerId,
    Guid RiderId,
    TripPerson By,
    CancelReason Reason,
    FineCause Cause,
    bool HadTravelled,
    bool IsSamePair,
    DateTimeOffset At,
    CancelDecision? Decision,
    int Version)
{
    internal static TeamCancel Of(CancelRecord record) => new(
        record.Id.Value,
        record.TripId,
        record.CustomerId,
        record.RiderId,
        record.By,
        record.Reason,
        record.Cause,
        record.HadTravelled,
        record.IsSamePair,
        record.At,
        record.Decision,
        record.Version);
}

public sealed record ListCancels : IQuery<IReadOnlyList<TeamCancel>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideFines);
}

public sealed class ListCancelsHandler(IFineStore store) : IRequestHandler<ListCancels, IReadOnlyList<TeamCancel>>
{
    public async Task<Result<IReadOnlyList<TeamCancel>>> HandleAsync(ListCancels request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<TeamCancel>>([.. (await store.ListRecordsToLookAtAsync(cancellationToken)).Select(TeamCancel.Of)]);
}

public sealed record DecideCancel(Guid Id, bool IsOtherAtFault, string? Reason, int Version) : ICommand<TeamCancel>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideFines);

    public AuditSubject Audit => new("ride_cancels.decide", Id.ToString(), Reason);
}

public sealed class DecideCancelHandler(IFineStore store, FineDesk desk, ICurrentUser user, TimeProvider clock) : IRequestHandler<DecideCancel, TeamCancel>
{
    public async Task<Result<TeamCancel>> HandleAsync(DecideCancel request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await store.FindRecordAsync(request.Id, cancellationToken) is not { } record)
        {
            return new Error(FineErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (user.AccountId == record.CustomerId || user.AccountId == record.RiderId)
        {
            return new Error(FineErrorCodes.OwnCase, ErrorKind.Forbidden);
        }

        if (record.Version != request.Version || !record.NeedsLook)
        {
            return new Error(FineErrorCodes.Decided, ErrorKind.Conflict);
        }

        if (request.IsOtherAtFault && record.WasClaim())
        {
            var other = record.Other();
            var account = record.AccountOf(other);
            await store.LockAsync(record.CustomerId, cancellationToken);
            await store.LockAsync(record.RiderId, cancellationToken);
            var paisa = await desk.FineForAsync(account, cancellationToken) == 0 ? 0 : record.FinePaisa;
            await desk.GiveAsync(record, other, paisa, cancellationToken);
            await desk.CountInAsync(account, cancellationToken);
        }

        record.Decide(request.IsOtherAtFault && record.WasClaim(), clock.GetUtcNow());
        return TeamCancel.Of(record);
    }
}

public sealed record TeamPause(Guid AccountId, DateTimeOffset GivenAt, DateTimeOffset Until, int Times);

public sealed record ListPauses : IQuery<IReadOnlyList<TeamPause>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideFines);
}

public sealed class ListPausesHandler(IFineStore store, TimeProvider clock) : IRequestHandler<ListPauses, IReadOnlyList<TeamPause>>
{
    public async Task<Result<IReadOnlyList<TeamPause>>> HandleAsync(ListPauses request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<TeamPause>>(
        [
            .. (await store.ListPausesAsync(clock.GetUtcNow(), cancellationToken))
                .Select(pause => new TeamPause(pause.Id.Value, pause.GivenAt, pause.Until, pause.Times)),
        ]);
}

public sealed record LiftPause(Guid AccountId, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideFines);

    public AuditSubject Audit => new("ride_pauses.lift", AccountId.ToString(), Reason);
}

public sealed class LiftPauseHandler(IFineStore store, IChangeSignals signals, ICurrentUser user, TimeProvider clock) : IRequestHandler<LiftPause, Unit>
{
    public async Task<Result<Unit>> HandleAsync(LiftPause request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (user.AccountId == request.AccountId)
        {
            return new Error(FineErrorCodes.OwnCase, ErrorKind.Forbidden);
        }

        var now = clock.GetUtcNow();
        await store.LockAsync(request.AccountId, cancellationToken);

        if (await store.FindPauseAsync(request.AccountId, cancellationToken) is not { } pause || !pause.HoldsAt(now))
        {
            return new Error(FineErrorCodes.Unknown, ErrorKind.NotFound, "accountId");
        }

        pause.Lift(now);
        await signals.TellAsync(request.AccountId, cancellationToken);
        return Unit.Value;
    }
}
