using Platform.Dangers;

namespace Platform.Evidence.Domain.Reports;

public sealed record Support(int Riders, int Trips)
{
    private const double UnknownAccuracyMetres = 50;
    private const double BestAccuracyMetres = 1;

    public static Support Of(IReadOnlyCollection<Report> reports, TimeSpan sameTrip)
    {
        var riders = reports
            .Where(report => report.ReporterId is not null)
            .GroupBy(report => report.ReporterId, report => report.Sighting.SeenAt)
            .ToArray();
        return new Support(riders.Length, riders.Sum(times => CountTrips([.. times.Order()], sameTrip)));
    }

    public static Place FindMiddle(IReadOnlyCollection<Report> reports)
    {
        var weighed = reports.Select(report => (report.Sighting, Weight: Weigh(report.Sighting))).ToArray();
        var all = weighed.Sum(one => one.Weight);
        return Place.Create(
            weighed.Sum(one => one.Sighting.Latitude * one.Weight) / all,
            weighed.Sum(one => one.Sighting.Longitude * one.Weight) / all);
    }

    private static int CountTrips(DateTimeOffset[] times, TimeSpan sameTrip) =>
        1 + times.Zip(times.Skip(1)).Count(pair => pair.Second - pair.First > sameTrip);

    private static double Weigh(Sighting sighting) =>
        Math.Pow(Math.Max(sighting.AccuracyMetres ?? UnknownAccuracyMetres, BestAccuracyMetres), -2);
}
