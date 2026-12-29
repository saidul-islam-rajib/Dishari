using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Application.Trust;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Reports;

public sealed record SendReport : ICommand<ReportView>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;

    public Guid Id { get; init; }

    public string? Type { get; init; }

    public PlaceInput? Place { get; init; }

    public double? AccuracyMetres { get; init; }

    public double? PhoneMetres { get; init; }

    public bool Pretended { get; init; }

    public int? Direction { get; init; }

    public RoadHeight Height { get; init; }

    public string? Note { get; init; }

    public DateTimeOffset? SeenAt { get; init; }

    public IReadOnlyList<Guid>? Files { get; init; }

    internal Sighting ToSighting()
    {
        var place = Dangers.Place.Create(Place!.Latitude!.Value, Place.Longitude!.Value);
        return new Sighting
        {
            Type = Type!,
            Latitude = place.Latitude,
            Longitude = place.Longitude,
            AccuracyMetres = AccuracyMetres,
            PhoneMetres = PhoneMetres,
            Pretended = Pretended,
            Direction = Direction,
            Height = Height,
            Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(),
            SeenAt = DateTimeOffset.FromUnixTimeMilliseconds(SeenAt!.Value.ToUnixTimeMilliseconds()),
        };
    }
}

public sealed class SendReportValidator : AbstractValidator<SendReport>
{
    public SendReportValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Type).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.SeenAt).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Height).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Place).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Place!.Latitude).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(request => request.Place is not null);
        RuleFor(request => request.Place!.Longitude).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(request => request.Place is not null);
        RuleForEach(request => request.Files).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class SendReportHandler(
    IReportStore reports,
    SenderCheck senders,
    ReportRules rules,
    SameHole holes,
    FraudCheck fraud,
    RiderConfirmation confirmation,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<SendReport, ReportView>
{
    public async Task<Result<ReportView>> HandleAsync(SendReport request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reporter = user.AccountId!.Value;
        var id = new ReportId(request.Id);
        var sighting = request.ToSighting();
        Guid[] files = [.. (request.Files ?? []).Distinct()];
        await reports.WaitForTurnAsync(reporter, cancellationToken);

        if (await reports.FindAsync(id, cancellationToken) is { } known)
        {
            return known.IsSameAs(reporter, sighting, files)
                ? ReportView.Of(known, await reports.ListFilesAsync(files, cancellationToken))
                : new Error(ReportErrorCodes.AlreadyThere, ErrorKind.Conflict, "id");
        }

        var allowed = (await senders.ReadStandingAsync(reporter, cancellationToken)).CheckReports();

        if (allowed.Succeeded)
        {
            allowed = rules.Check(sighting, files.Length);
        }

        if (allowed.Succeeded)
        {
            allowed = await rules.CheckCountAsync(reporter, cancellationToken);
        }

        if (!allowed.Succeeded)
        {
            return Result.Failure<ReportView>(allowed.Errors);
        }

        var uploads = await reports.ListFilesAsync(files, cancellationToken);

        if (uploads.Any(upload => upload.OwnerId != reporter))
        {
            return new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound, "files");
        }

        if (await reports.UsesAnyAsync(files, cancellationToken))
        {
            return new Error(ReportErrorCodes.FileUsed, ErrorKind.Conflict, "files");
        }

        var report = new Report(id, reporter, sighting, files, clock.GetUtcNow());
        var lead = await holes.JoinAsync(report, cancellationToken);
        await fraud.MarkAsync(report, lead, cancellationToken);
        reports.Add(report);
        await confirmation.TryAsync(lead, report, cancellationToken);
        return ReportView.Of(report, uploads);
    }
}

public sealed class ReportRules(
    IReportStore reports,
    IDangerTypeCatalog types,
    DangerChecks checks,
    ReportLimits limits,
    ISettings settings,
    TimeProvider clock)
{
    private static readonly TimeSpan _window = TimeSpan.FromHours(24);

    public Result<Unit> Check(Sighting sighting, int files)
    {
        ArgumentNullException.ThrowIfNull(sighting);

        if (types.All.SingleOrDefault(type => type.Key == sighting.Type) is not { } type)
        {
            return new Error(DangerTypeErrorCodes.Unknown, ErrorKind.NotFound, "type");
        }

        var seen = checks.CheckSeen(new Place(sighting.Latitude, sighting.Longitude), sighting.Direction, sighting.Note, type);
        var known = limits.Check(sighting, files, clock.GetUtcNow());
        Error[] errors = [.. seen.Errors, .. known.Errors];
        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    public Result<Unit> Check(DangerDetails hole)
    {
        ArgumentNullException.ThrowIfNull(hole);
        return types.All.SingleOrDefault(type => type.Key == hole.Type) is { } type
            ? checks.Check(hole, type)
            : new Error(DangerTypeErrorCodes.Unknown, ErrorKind.NotFound, "type");
    }

    public async Task<Result<Unit>> CheckCountAsync(Guid reporterId, CancellationToken cancellationToken)
    {
        var limit = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.ReportsADay);
        var now = clock.GetUtcNow();
        var times = await reports.ListTimesAsync(reporterId, now - _window, cancellationToken);

        return times.Count < limit
            ? Unit.Value
            : new Error(
                ReportErrorCodes.TooMany,
                ErrorKind.Limited,
                details: new Dictionary<string, object>
                {
                    ["limit"] = limit,
                    ["hours"] = (int)Math.Ceiling((times[^limit] + _window - now).TotalHours),
                });
    }
}
