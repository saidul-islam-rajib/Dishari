using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Live.Domain.Rides;

namespace Platform.Live.Application.Rides;

public sealed record RideReportReceived(Guid Id);

public sealed record SendRideReport(Guid Id, string? System, string? Version, RideCounts? Counts, Vehicle? Vehicle = null, Seat? Seat = null, string? Phone = null) : ICommand<RideReportReceived>
{
    public static AccessRule Access { get; } = AccessRule.Anyone;
}

public sealed class SendRideReportValidator : AbstractValidator<SendRideReport>
{
    public const int LongestText = 32;
    public const int LongestPhone = 64;
    private const double MostKmh = 250;
    public const int MostMinutes = 24 * 60;
    private const int SecondsInMinute = 60;
    private const int MostTimes = 10_000;
    private const int Whole = 100;

    public SendRideReportValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.System).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Version).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Phone).MaximumLength(LongestPhone).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Vehicle).IsInEnum().WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Seat).IsInEnum().WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Counts).Cascade(CascadeMode.Stop)
            .NotNull().WithErrorCode(RequestErrorCodes.Required)
            .Must(counts => IsPossible(counts!)).WithErrorCode(RequestErrorCodes.OutOfRange);
    }

    private static bool IsPossible(RideCounts counts)
    {
        var seconds = (counts.Minutes + 1) * SecondsInMinute;
        int[] times = [counts.Warnings, counts.Repeats, counts.Late, counts.Beeps, counts.Failures, counts.Restarts];

        return counts.Minutes is >= 0 and <= MostMinutes
            && counts.PausedSeconds >= 0
            && counts.NoMapSeconds >= 0
            && (long)counts.PausedSeconds + counts.NoMapSeconds <= seconds
            && times.All(count => count is >= 0 and <= MostTimes)
            && counts.Speeds is { Warned: { } warned, Late: { } late, Silent: { } silent }
            && new[] { warned, late, silent }.All(speeds => speeds.IsPossible(MostTimes, MostKmh))
            && counts.BatteryUsed is null or (>= 0 and <= Whole);
    }
}

public sealed class SendRideReportHandler(IRideReportStore reports, RideMeter meter, ISettings settings, TimeProvider clock)
    : IRequestHandler<SendRideReport, RideReportReceived>
{
    public async Task<Result<RideReportReceived>> HandleAsync(SendRideReport request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new RideReportId(request.Id);

        if (!await reports.IsKnownAsync(id, cancellationToken))
        {
            var values = await settings.ReadAsync(cancellationToken);
            var failed = request.Counts!.Failed(values.WholeNumber(LiveSettings.FailedPausedPercent));
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            reports.Add(new RideReport(id, today, request.System!, request.Version!, new Travel(request.Vehicle, request.Seat, request.Phone), request.Counts, failed));
            meter.Count(failed);
        }

        return new RideReportReceived(request.Id);
    }
}
