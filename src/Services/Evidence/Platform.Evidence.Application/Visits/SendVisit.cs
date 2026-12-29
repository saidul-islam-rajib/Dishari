using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Visits;

namespace Platform.Evidence.Application.Visits;

public sealed record SendVisit : ICommand<VisitKept>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.VisitHoles);

    public AuditSubject Audit => new("visits.send", HoleId.ToString(), null) { NeedsReason = false };

    public Guid Id { get; init; }

    public Guid HoleId { get; init; }

    public VisitResult Result { get; init; }

    public PlaceInput? Place { get; init; }

    public double? AccuracyMetres { get; init; }

    public bool Pretended { get; init; }

    public DateTimeOffset? SeenAt { get; init; }

    public IReadOnlyList<Guid>? Files { get; init; }

    internal Sight ToSight() => new(
        HoleId,
        Result,
        Dangers.Place.Create(Place!.Latitude!.Value, Place.Longitude!.Value),
        AccuracyMetres!.Value,
        DateTimeOffset.FromUnixTimeMilliseconds(SeenAt!.Value.ToUnixTimeMilliseconds()),
        Files![0]);
}

public sealed record VisitKept(Guid Id, bool Proven);

public sealed class SendVisitValidator : AbstractValidator<SendVisit>
{
    public SendVisitValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.HoleId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Result).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.SeenAt).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.AccuracyMetres).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Place)
            .Must(place => place is { Latitude: not null, Longitude: not null }).WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Files)
            .Must(files => files is { Count: 1 } && files[0] != Guid.Empty).WithErrorCode(VisitErrorCodes.OnePicture);
    }
}

public sealed class SendVisitHandler(
    IVisitStore visits,
    IReportStore reports,
    VisitProofs proofs,
    ReportLimits limits,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<SendVisit, VisitKept>
{
    public async Task<Result<VisitKept>> HandleAsync(SendVisit request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var visitor = user.AccountId!.Value;
        var id = new VisitId(request.Id);
        var sight = request.ToSight();
        var now = clock.GetUtcNow();
        await visits.WaitForTurnAsync(visitor, cancellationToken);

        if (await visits.FindAsync(id, cancellationToken) is { } known)
        {
            return known.IsSameAs(visitor, sight)
                ? Show(known)
                : new Error(VisitErrorCodes.AlreadyThere, ErrorKind.Conflict, "id");
        }

        Error[] errors = [.. FindFaults(request, sight), .. limits.CheckTime(sight.SeenAt, now, "seenAt").Errors];

        if (errors.Length > 0)
        {
            return Result.Failure<VisitKept>(errors);
        }

        if (await reports.UsesAnyAsync([sight.FileId], cancellationToken)
            || await visits.FindOfFileAsync(visitor, sight.FileId, cancellationToken) is not null)
        {
            return new Error(ReportErrorCodes.FileUsed, ErrorKind.Conflict, "files");
        }

        var visit = new Visit(id, visitor, sight, now);
        visits.Add(visit);
        await proofs.TryAsync(visit, cancellationToken);
        return Show(visit);
    }

    private IEnumerable<Error> FindFaults(SendVisit request, Sight sight)
    {
        if (request.Pretended)
        {
            yield return new Error(VisitErrorCodes.Pretended, ErrorKind.Invalid, "pretended");
        }

        if (!sight.Place.IsReal || !(sight.AccuracyMetres >= 0 && sight.AccuracyMetres <= limits.LeastAccuracyMetres))
        {
            yield return new Error(ReportErrorCodes.PlaceUnsure, ErrorKind.Invalid, "accuracyMetres");
        }
    }

    private static VisitKept Show(Visit visit) => new(visit.Id.Value, visit.ProvenAt is not null);
}
