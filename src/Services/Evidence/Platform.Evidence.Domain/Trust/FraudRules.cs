using Platform.Dangers;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Domain.Trust;

public sealed record RiderPast(
    bool IsTrusted,
    DateTimeOffset? FirstReportAt,
    int Score,
    int SameHoleReports,
    bool HasCompany,
    IReadOnlyCollection<Sighting> Neighbours);

public sealed record FraudRules(
    int FarMetres, int FastestKmh, int Repeats, TimeSpan NewFor, int LowScore)
{
    private const double SecondsInHour = 3600;
    private const double MetresInKilometre = 1000;

    public IReadOnlyList<FraudSign> Find(Sighting sighting, RiderPast past, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sighting);
        ArgumentNullException.ThrowIfNull(past);
        (FraudSign Sign, bool IsSeen)[] signs =
        [
            (FraudSign.PretendedPlace, sighting.Pretended),
            (FraudSign.PlaceNotConfirmed, sighting is { AccuracyMetres: null, PhoneMetres: null }),
            (FraudSign.WasElsewhere, sighting.PhoneMetres > FarMetres),
            (FraudSign.TooFast, sighting.IsMeasured && past.Neighbours.Any(other => IsTooFast(sighting, other))),
            (FraudSign.RepeatedReport, past.SameHoleReports + 1 >= Repeats),
            (FraudSign.NewRider, !past.IsTrusted && !(past.FirstReportAt <= now - NewFor)),
            (FraudSign.TravelTogether, past.HasCompany),
            (FraudSign.LowTrust, past.Score < LowScore),
        ];
        return [.. signs.Where(sign => sign.IsSeen).Select(sign => sign.Sign)];
    }

    private bool IsTooFast(Sighting one, Sighting other)
    {
        var metres = new Place(one.Latitude, one.Longitude).MetresTo(new Place(other.Latitude, other.Longitude));
        var unsure = FarMetres + one.AccuracyMetres!.Value + other.AccuracyMetres!.Value;
        var hours = (one.SeenAt - other.SeenAt).Duration().TotalSeconds / SecondsInHour;
        return (metres - unsure) / MetresInKilometre > FastestKmh * hours;
    }
}
