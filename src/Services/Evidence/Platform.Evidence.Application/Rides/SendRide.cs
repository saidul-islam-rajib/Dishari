using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Application.Rides;

public sealed record SendRide : ICommand<RideKept>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RecordRides);

    public AuditSubject Audit => new("rides.send", Id.ToString(), null) { NeedsReason = false };

    public Guid Id { get; init; }

    public DateTimeOffset? StartedAt { get; init; }

    public DateTimeOffset? EndedAt { get; init; }

    public DateTimeOffset? PhoneTime { get; init; }

    public IReadOnlyList<RidePart>? Parts { get; init; }

    public IReadOnlyList<TrackPoint>? Points { get; init; }

    public IReadOnlyList<FeltBump>? Bumps { get; init; }

    internal FilmedRide ToFilmed() => new(StartedAt!.Value, EndedAt!.Value, Parts ?? [], Points ?? [], Bumps ?? []);
}

public sealed record RideKept(Guid Id, int Bumps, int Pictures)
{
    internal static RideKept Of(Ride ride) =>
        new(ride.Id.Value, ride.Bumps.Count, ride.Bumps.Sum(bump => bump.Pictures.Count));
}

public sealed class SendRideValidator : AbstractValidator<SendRide>
{
    public SendRideValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.StartedAt).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.EndedAt).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleForEach(request => request.Parts).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleForEach(request => request.Points).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleForEach(request => request.Bumps)
            .Must(bump => bump?.Shape is not null).WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class SendRideHandler(
    IRideStore rides,
    RideVideos videos,
    RideLimits limits,
    ReportLimits reportLimits,
    RoadGrid grid,
    LocalCalendar calendar,
    ISettings settings,
    IIdentifierSource identifiers,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<SendRide, RideKept>
{
    public async Task<Result<RideKept>> HandleAsync(SendRide request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var collector = user.AccountId!.Value;
        var id = new RideId(request.Id);
        await rides.WaitForTurnAsync(collector, cancellationToken);

        if (await rides.FindAsync(id, cancellationToken) is { } known)
        {
            return known.CollectorId == collector
                ? RideKept.Of(known)
                : new Error(RideErrorCodes.AlreadyThere, ErrorKind.Conflict, "id");
        }

        var now = clock.GetUtcNow();
        var clockFault = now - (request.PhoneTime ?? now);
        var filmed = request.ToFilmed();
        Error[] errors =
        [
            .. limits.Check(filmed).Errors,
            .. reportLimits.CheckTime(filmed.StartedAt + clockFault, now, "startedAt").Errors,
        ];

        if (errors.Length > 0)
        {
            return Result.Failure<RideKept>(errors);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var plan = new PicturePlan(
            values.WholeNumber(EvidenceSettings.PicturesABump),
            values.WholeNumber(EvidenceSettings.PictureMetres),
            limits.LongestGapMs,
            ReadLessons(values));
        var ride = new Ride(id, collector, filmed, plan, identifiers.Next, clockFault, now);
        rides.Add(ride);
        await videos.AskAsync(ride, cancellationToken);
        return RideKept.Of(ride);
    }

    private LessonChoice? ReadLessons(SettingValues values) => values.Switch(EvidenceSettings.LessonsFromRides)
        ? new LessonChoice(
            values.WholeNumber(EvidenceSettings.LessonMetres),
            values.WholeNumber(EvidenceSettings.LessonsARide),
            grid.BorderMetres,
            values.WholeNumber(EvidenceSettings.LessonsFromHour),
            values.WholeNumber(EvidenceSettings.LessonsToHour),
            calendar.Zone,
            LessonArea.Read(values.Text(EvidenceSettings.LessonPlaces)))
        : null;
}
