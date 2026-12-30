namespace Platform.Evidence.Domain.Finds;

public sealed record JudgedFind(double Certainty, bool IsRight);

public sealed record ChanceRules(double ShiftDoubt, double SlopeDoubt, double LeastSlope, double Edge);

public sealed class ChanceScale
{
    private const int MostSteps = 50;
    private const double Settled = 1e-9;

    private readonly ChanceRules _rules;
    private readonly double _middle;
    private readonly double _shift;
    private readonly double _slope;

    private ChanceScale(ChanceRules rules, double middle, double shift, double slope) =>
        (_rules, _middle, _shift, _slope) = (rules, middle, shift, slope);

    public static ChanceScale Fit(
        IReadOnlyCollection<JudgedFind> judged, double level, double measured, ChanceRules rules)
    {
        ArgumentNullException.ThrowIfNull(judged);
        ArgumentNullException.ThrowIfNull(rules);
        var middle = ToOdds((level + 1) / 2, rules.Edge);
        var usual = ToOdds(measured, rules.Edge);
        var (shift, slope) = (usual, 1d);
        var examples = judged.Select(find => (Odds: ToOdds(find.Certainty, rules.Edge) - middle, Right: find.IsRight ? 1 : 0)).ToArray();
        var (shiftTrust, slopeTrust) = (1 / Math.Pow(rules.ShiftDoubt, 2), 1 / Math.Pow(rules.SlopeDoubt, 2));

        for (var step = 0; step < MostSteps; step++)
        {
            var (pullShift, pullSlope) = (shiftTrust * (shift - usual), slopeTrust * (slope - 1));
            var (bendShift, bendBoth, bendSlope) = (shiftTrust, 0d, slopeTrust);

            foreach (var (odds, right) in examples)
            {
                var chance = ToChance(shift + (slope * odds));
                var bend = chance * (1 - chance);
                pullShift += chance - right;
                pullSlope += (chance - right) * odds;
                bendShift += bend;
                bendBoth += bend * odds;
                bendSlope += bend * odds * odds;
            }

            var whole = (bendShift * bendSlope) - (bendBoth * bendBoth);
            var nextShift = shift - Math.Clamp(((bendSlope * pullShift) - (bendBoth * pullSlope)) / whole, -1, 1);
            var nextSlope = Math.Max(
                rules.LeastSlope, slope - Math.Clamp(((bendShift * pullSlope) - (bendBoth * pullShift)) / whole, -1, 1));
            var moved = Math.Abs(nextShift - shift) + Math.Abs(nextSlope - slope);
            (shift, slope) = (nextShift, nextSlope);

            if (moved < Settled)
            {
                break;
            }
        }

        return new ChanceScale(rules, middle, shift, slope);
    }

    public double ChanceOf(double certainty) =>
        ToChance(_shift + (_slope * (ToOdds(certainty, _rules.Edge) - _middle)));

    private static double ToOdds(double chance, double edge)
    {
        var kept = Math.Clamp(chance, edge, 1 - edge);
        return Math.Log(kept / (1 - kept));
    }

    private static double ToChance(double odds) => 1 / (1 + Math.Exp(-odds));
}
