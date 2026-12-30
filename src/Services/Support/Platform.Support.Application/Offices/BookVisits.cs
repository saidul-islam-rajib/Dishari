using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Domain.Offices;

namespace Platform.Support.Application.Offices;

public sealed record OpenOffice(Guid Id, string Name, string Address, IReadOnlyList<OfficeHours> Hours);

public sealed record OwnVisit(
    Guid Id, long Number, string Office, string Address, Guid OfficeId, DateTimeOffset StartsAt, VisitState State, string? About, string? Reason, bool CanChange);

public sealed class OwnVisits(
    IOfficeStore offices, OfficeTimes times, IPersonalData personalData, ISettings settings, ICurrentUser user, TimeProvider clock)
{
    public Guid AccountId => user.AccountId!.Value;

    public async Task<Result<OfficeVisit>> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await offices.FindVisitAsync(new OfficeVisitId(id), cancellationToken) is { } visit && visit.AccountId == AccountId
            ? visit
            : new Error(OfficeErrorCodes.UnknownVisit, ErrorKind.NotFound, "id");

    public async Task<Result<SupportOffice>> TakeTimeAsync(
        Guid officeId, DateTimeOffset startsAt, OfficeVisitId? except, CancellationToken cancellationToken)
    {
        await offices.LockAsync(officeId, cancellationToken);

        if (await offices.FindAsync(new SupportOfficeId(officeId), cancellationToken) is not { } office)
        {
            return new Error(OfficeErrorCodes.Unknown, ErrorKind.NotFound, "officeId");
        }

        var free = await times.CheckFreeAsync(office, startsAt, except, cancellationToken);
        return free.Succeeded ? office : Result.Failure<SupportOffice>(free.Errors);
    }

    public async Task<IReadOnlyList<OwnVisit>> ListAsync(CancellationToken cancellationToken)
    {
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.VisitsShown);
        var known = (await offices.ListAsync(cancellationToken)).ToDictionary(office => office.Id);
        return
        [
            .. (await offices.ListOwnAsync(AccountId, most, cancellationToken))
                .Select(visit => Show(visit, known.GetValueOrDefault(visit.OfficeId))),
        ];
    }

    public OwnVisit Show(OfficeVisit visit, SupportOffice? office)
    {
        ArgumentNullException.ThrowIfNull(visit);
        return new OwnVisit(
            visit.Id.Value,
            visit.Number,
            office?.Name ?? string.Empty,
            office?.Address ?? string.Empty,
            visit.OfficeId.Value,
            visit.StartsAt,
            visit.State,
            visit.AboutContent is { } about ? personalData.Reveal(about) : null,
            visit.Reason,
            visit.IsAhead(clock.GetUtcNow()));
    }
}

public sealed record ListOpenOffices : IQuery<IReadOnlyList<OpenOffice>>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class ListOpenOfficesHandler(IOfficeStore offices) : IRequestHandler<ListOpenOffices, IReadOnlyList<OpenOffice>>
{
    public async Task<Result<IReadOnlyList<OpenOffice>>> HandleAsync(ListOpenOffices request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<OpenOffice>>(
        [
            .. (await offices.ListAsync(cancellationToken))
                .Where(office => office.Hours.Count > 0)
                .Select(office => new OpenOffice(office.Id.Value, office.Name, office.Address, office.Hours)),
        ]);
}

public sealed record ListFreeTimes(Guid Id, Guid? Except) : IQuery<IReadOnlyList<DateTimeOffset>>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class ListFreeTimesHandler(IOfficeStore offices, OfficeTimes times, OwnVisits own)
    : IRequestHandler<ListFreeTimes, IReadOnlyList<DateTimeOffset>>
{
    public async Task<Result<IReadOnlyList<DateTimeOffset>>> HandleAsync(ListFreeTimes request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await offices.FindAsync(new SupportOfficeId(request.Id), cancellationToken) is not { } office)
        {
            return new Error(OfficeErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var except = request.Except is { } id ? await own.FindAsync(id, cancellationToken) : null;
        return Result.Success(await times.ListFreeAsync(
            office, except is { Succeeded: true } ? except.Value.Id : null, cancellationToken));
    }
}

public sealed record BookVisit(Guid Id, Guid OfficeId, DateTimeOffset? StartsAt, string? About) : ICommand<OwnVisit>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class BookVisitValidator : AbstractValidator<BookVisit>
{
    public const int LongestAbout = 500;

    public BookVisitValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.OfficeId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.StartsAt).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.About).MaximumLength(LongestAbout).WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed class BookVisitHandler(
    IOfficeStore offices, OwnVisits own, ISettings settings, IPersonalData personalData, TimeProvider clock)
    : IRequestHandler<BookVisit, OwnVisit>
{
    public async Task<Result<OwnVisit>> HandleAsync(BookVisit request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await offices.LockAsync(own.AccountId, cancellationToken);

        if (await offices.FindVisitAsync(new OfficeVisitId(request.Id), cancellationToken) is not null)
        {
            var known = await own.FindAsync(request.Id, cancellationToken);
            return known.Succeeded
                ? own.Show(known.Value, await offices.FindAsync(known.Value.OfficeId, cancellationToken))
                : Result.Failure<OwnVisit>(known.Errors);
        }

        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.VisitsAhead);

        if (await offices.CountAheadAsync(own.AccountId, clock.GetUtcNow(), cancellationToken) >= most)
        {
            return new Error(OfficeErrorCodes.TooManyVisits, ErrorKind.Conflict);
        }

        var startsAt = request.StartsAt!.Value.ToUniversalTime();
        var office = await own.TakeTimeAsync(request.OfficeId, startsAt, null, cancellationToken);

        if (!office.Succeeded)
        {
            return Result.Failure<OwnVisit>(office.Errors);
        }

        var visit = new OfficeVisit(
            new OfficeVisitId(request.Id),
            await offices.NextNumberAsync(cancellationToken),
            own.AccountId,
            office.Value.Id,
            startsAt,
            string.IsNullOrWhiteSpace(request.About) ? null : personalData.Protect(request.About.Trim()));
        offices.Add(visit);
        return own.Show(visit, office.Value);
    }
}

public sealed record MoveVisit(Guid Id, Guid OfficeId, DateTimeOffset? StartsAt) : ICommand<OwnVisit>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class MoveVisitValidator : AbstractValidator<MoveVisit>
{
    public MoveVisitValidator()
    {
        RuleFor(request => request.OfficeId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.StartsAt).NotNull().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class MoveVisitHandler(IOfficeStore offices, OwnVisits own, TimeProvider clock) : IRequestHandler<MoveVisit, OwnVisit>
{
    public async Task<Result<OwnVisit>> HandleAsync(MoveVisit request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await offices.LockAsync(own.AccountId, cancellationToken);
        var found = await own.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnVisit>(found.Errors);
        }

        var startsAt = request.StartsAt!.Value.ToUniversalTime();
        var office = await own.TakeTimeAsync(request.OfficeId, startsAt, found.Value.Id, cancellationToken);

        if (!office.Succeeded)
        {
            return Result.Failure<OwnVisit>(office.Errors);
        }

        var moved = found.Value.Move(office.Value.Id, startsAt, clock.GetUtcNow());
        return moved.Succeeded ? own.Show(found.Value, office.Value) : Result.Failure<OwnVisit>(moved.Errors);
    }
}

public sealed record CancelVisit(Guid Id) : ICommand<OwnVisit>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class CancelVisitHandler(IOfficeStore offices, OwnVisits own, TimeProvider clock) : IRequestHandler<CancelVisit, OwnVisit>
{
    public async Task<Result<OwnVisit>> HandleAsync(CancelVisit request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await offices.LockAsync(own.AccountId, cancellationToken);
        var found = await own.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnVisit>(found.Errors);
        }

        var cancelled = found.Value.State == VisitState.Cancelled ? Unit.Value : found.Value.Cancel(clock.GetUtcNow());
        return cancelled.Succeeded
            ? own.Show(found.Value, await offices.FindAsync(found.Value.OfficeId, cancellationToken))
            : Result.Failure<OwnVisit>(cancelled.Errors);
    }
}

public sealed record ListOwnVisits : IQuery<IReadOnlyList<OwnVisit>>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class ListOwnVisitsHandler(OwnVisits own) : IRequestHandler<ListOwnVisits, IReadOnlyList<OwnVisit>>
{
    public async Task<Result<IReadOnlyList<OwnVisit>>> HandleAsync(ListOwnVisits request, CancellationToken cancellationToken) =>
        Result.Success(await own.ListAsync(cancellationToken));
}
