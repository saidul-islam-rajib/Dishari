using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Domain.Trust;

public sealed record PastReport(ReportState State, IReadOnlyList<FraudSign> Signs);

public sealed record TrustPoints(
    int Start, int Most, int Approved, int Rejected, IReadOnlyDictionary<FraudSign, int> Signs)
{
    public int Count(IEnumerable<PastReport> reports) =>
        Math.Clamp(Start + reports.Sum(CountOne), 0, Most);

    private int CountOne(PastReport report)
    {
        var decided = report.State switch
        {
            ReportState.Approved => Approved,
            ReportState.Rejected => Rejected,
            _ => 0,
        };
        return decided + report.Signs.Sum(sign => Signs.GetValueOrDefault(sign));
    }
}
