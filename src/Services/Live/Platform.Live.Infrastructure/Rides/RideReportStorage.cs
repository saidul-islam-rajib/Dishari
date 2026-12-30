using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Live.Application.Rides;
using Platform.Live.Domain.Rides;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.Rides;

internal sealed class RideReportStore(LiveContext context) : IRideReportStore
{
    public Task<bool> IsKnownAsync(RideReportId id, CancellationToken cancellationToken) =>
        context.RideReports.AnyAsync(report => report.Id == id, cancellationToken);

    public void Add(RideReport report) => context.RideReports.Add(report);

    public async Task<IReadOnlyList<RideDay>> SumDaysAsync(DateOnly from, CancellationToken cancellationToken) =>
        await context.RideReports
            .Where(report => report.Day >= from)
            .GroupBy(report => report.Day)
            .Select(day => new RideDay(
                day.Key,
                day.Count(),
                day.Count(report => report.Failed),
                day.Sum(report => (long)report.Minutes),
                day.Sum(report => (long)report.PausedSeconds),
                day.Sum(report => (long)report.NoMapSeconds),
                day.Sum(report => (long)report.Warnings),
                day.Sum(report => (long)report.Repeats),
                day.Sum(report => (long)report.Late),
                day.Sum(report => (long)report.Beeps),
                day.Sum(report => (long)report.Failures),
                day.Sum(report => (long)(report.BatteryUsed ?? 0)),
                day.Sum(report => report.BatteryUsed == null ? 0L : report.Minutes)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<KindSpeeds>> SumSpeedsAsync(DateOnly from, CancellationToken cancellationToken) =>
        await context.RideReports
            .Where(report => report.Day >= from && report.Seat == Seat.Driver)
            .GroupBy(report => new { report.Vehicle, report.Phone })
            .Select(kind => new KindSpeeds(
                kind.Key.Vehicle,
                kind.Key.Phone,
                kind.Count(),
                new SpeedSums
                {
                    Passes = kind.Sum(report => report.Warned.Passes),
                    Speed = kind.Sum(report => report.Warned.Speed),
                    Drop = kind.Sum(report => report.Warned.Drop),
                    DropSquares = kind.Sum(report => report.Warned.DropSquares),
                },
                new SpeedSums
                {
                    Passes = kind.Sum(report => report.WarnedLate.Passes),
                    Speed = kind.Sum(report => report.WarnedLate.Speed),
                    Drop = kind.Sum(report => report.WarnedLate.Drop),
                    DropSquares = kind.Sum(report => report.WarnedLate.DropSquares),
                },
                new SpeedSums
                {
                    Passes = kind.Sum(report => report.Silent.Passes),
                    Speed = kind.Sum(report => report.Silent.Speed),
                    Drop = kind.Sum(report => report.Silent.Drop),
                    DropSquares = kind.Sum(report => report.Silent.DropSquares),
                }))
            .ToListAsync(cancellationToken);
}

internal sealed class RideReportMapping : IEntityTypeConfiguration<RideReport>
{
    public void Configure(EntityTypeBuilder<RideReport> builder)
    {
        builder.Property(report => report.System).HasMaxLength(SendRideReportValidator.LongestText);
        builder.Property(report => report.AppVersion).HasMaxLength(SendRideReportValidator.LongestText);
        builder.Property(report => report.Vehicle).HasConversion<string>();
        builder.Property(report => report.Seat).HasConversion<string>();
        builder.Property(report => report.Phone).HasMaxLength(SendRideReportValidator.LongestPhone);
        builder.ComplexProperty(report => report.Warned, sums => NameColumns(sums, "warned"));
        builder.ComplexProperty(report => report.WarnedLate, sums => NameColumns(sums, "late"));
        builder.ComplexProperty(report => report.Silent, sums => NameColumns(sums, "silent"));
        builder.HasIndex(report => report.Day);
    }

    private static void NameColumns(ComplexPropertyBuilder<SpeedSums> sums, string group)
    {
        sums.Property(value => value.Passes).HasColumnName($"{group}_passes");
        sums.Property(value => value.Speed).HasColumnName($"{group}_speed");
        sums.Property(value => value.Drop).HasColumnName($"{group}_drop");
        sums.Property(value => value.DropSquares).HasColumnName($"{group}_drop_squares");
    }
}
