using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Domain.Offices;

namespace Platform.Support.Application.Offices;

public sealed record VisitForTeam(
    Guid Id, long Number, Guid AccountId, string Office, DateTimeOffset StartsAt, VisitState State, string? About, string? Reason)
    : IPersonRecord;

public sealed record ListVisits(DateOnly? Day) : IQuery<IReadOnlyList<VisitForTeam>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageVisits);
}

public sealed class ListVisitsHandler(
    IOfficeStore offices, OfficeTimes times, IPersonalData personalData, LocalCalendar calendar, TimeProvider clock)
    : IRequestHandler<ListVisits, IReadOnlyList<VisitForTeam>>
{
    public async Task<Result<IReadOnlyList<VisitForTeam>>> HandleAsync(ListVisits request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var day = request.Day ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), calendar.Zone).DateTime);
        var names = (await offices.ListAsync(cancellationToken)).ToDictionary(office => office.Id, office => office.Name);
        var visits = await offices.ListOfDayAsync(
            times.At(day.ToDateTime(TimeOnly.MinValue)), times.At(day.AddDays(1).ToDateTime(TimeOnly.MinValue)), cancellationToken);
        return Result.Success<IReadOnlyList<VisitForTeam>>(
        [
            .. visits.Select(visit => new VisitForTeam(
                visit.Id.Value,
                visit.Number,
                visit.AccountId,
                names.GetValueOrDefault(visit.OfficeId, string.Empty),
                visit.StartsAt,
                visit.State,
                visit.AboutContent is { } about ? personalData.Reveal(about) : null,
                visit.Reason)),
        ]);
    }
}

public sealed record RefuseVisit(Guid Id, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageVisits);

    public AuditSubject Audit => new("support_visits.cancel", Id.ToString(), Reason);
}

public sealed class RefuseVisitHandler(IOfficeStore offices, TimeProvider clock) : IRequestHandler<RefuseVisit, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RefuseVisit request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await offices.FindVisitAsync(new OfficeVisitId(request.Id), cancellationToken) is { } visit
            ? visit.Cancel(clock.GetUtcNow(), request.Reason!.Trim())
            : new Error(OfficeErrorCodes.UnknownVisit, ErrorKind.NotFound, "id");
    }
}

public sealed record FinishVisit(Guid Id, bool Came) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageVisits);

    public AuditSubject Audit => new(Came ? "support_visits.came" : "support_visits.missed", Id.ToString(), null)
    {
        NeedsReason = false,
    };
}

public sealed class FinishVisitHandler(IOfficeStore offices, OfficeTimes times, TimeProvider clock)
    : IRequestHandler<FinishVisit, Unit>
{
    public async Task<Result<Unit>> HandleAsync(FinishVisit request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var early = request.Came ? await times.ReadLengthAsync(cancellationToken) : TimeSpan.Zero;
        return await offices.FindVisitAsync(new OfficeVisitId(request.Id), cancellationToken) is { } visit
            ? visit.Finish(request.Came, clock.GetUtcNow(), early)
            : new Error(OfficeErrorCodes.UnknownVisit, ErrorKind.NotFound, "id");
    }
}
