using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;

namespace Platform.Evidence.Tests.Trust;

public sealed class TrustPointsTests
{
    private static readonly TrustPoints _points =
        new(50, 100, 5, -10, new Dictionary<FraudSign, int> { [FraudSign.TooFast] = -15 });

    [Fact]
    public void Decisions_and_signs_move_the_score()
    {
        _points.Count([]).ShouldBe(50);
        _points.Count([Past(ReportState.Approved), Past(ReportState.Waiting), Past(ReportState.Unsure)]).ShouldBe(55);
        _points.Count([Past(ReportState.Rejected, FraudSign.TooFast, FraudSign.PlaceNotConfirmed)]).ShouldBe(25);
    }

    [Fact]
    public void The_score_stays_inside_its_limits()
    {
        _points.Count(Enumerable.Repeat(Past(ReportState.Approved), 50)).ShouldBe(100);
        _points.Count(Enumerable.Repeat(Past(ReportState.Rejected), 50)).ShouldBe(0);
    }

    private static PastReport Past(ReportState state, params FraudSign[] signs) => new(state, signs);
}
