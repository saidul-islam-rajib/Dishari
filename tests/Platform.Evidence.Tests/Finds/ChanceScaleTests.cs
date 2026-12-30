using Platform.Evidence.Domain.Finds;

namespace Platform.Evidence.Tests.Finds;

public sealed class ChanceScaleTests
{
    private const double Level = 0.5;
    private const double Measured = 0.8;

    private static readonly ChanceRules _rules = DrawnRide.Rules.Chance;

    [Fact]
    public void Without_a_decision_the_score_on_the_hidden_roads_counts()
    {
        var scale = Fit([]);

        scale.ChanceOf(0.75).ShouldBe(Measured, 1e-6);
        scale.ChanceOf(0.95).ShouldBeGreaterThan(Measured);
        scale.ChanceOf(0.5).ShouldBeLessThan(Measured);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.0)]
    [InlineData(4.0)]
    public void Ninety_means_that_ninety_of_a_hundred_are_right(double power)
    {
        var chance = new Random(7);
        JudgedFind[] judged = [.. Draw(chance, power, 5000)];
        JudgedFind[] fresh = [.. Draw(chance, power, 50_000)];
        var scale = Fit(judged);

        foreach (var group in fresh.GroupBy(find => (int)(scale.ChanceOf(find.Certainty) * 10)).Where(group => group.Count() > 1000))
        {
            group.Average(find => find.IsRight ? 1d : 0).ShouldBe(group.Average(find => scale.ChanceOf(find.Certainty)), 0.05);
        }
    }

    [Fact]
    public void A_few_decisions_move_the_chance_only_a_little()
    {
        var scale = Fit([new(0.75, false), new(0.75, false)]);

        scale.ChanceOf(0.75).ShouldBeInRange(0.45, 0.79);
    }

    [Fact]
    public void Always_right_never_means_certain()
    {
        var scale = Fit([.. Enumerable.Repeat(new JudgedFind(0.8, true), 500)]);

        scale.ChanceOf(0.8).ShouldBeInRange(0.97, 0.9999);
    }

    [Fact]
    public void Always_wrong_means_hardly_ever()
    {
        var scale = Fit([.. Enumerable.Repeat(new JudgedFind(0.9, false), 500)]);

        scale.ChanceOf(0.9).ShouldBeInRange(0.0001, 0.03);
    }

    [Fact]
    public void A_surer_find_is_never_less_likely_even_when_the_decisions_say_so()
    {
        var scale = Fit([.. Enumerable.Repeat(new JudgedFind(0.95, false), 200), .. Enumerable.Repeat(new JudgedFind(0.55, true), 200)]);

        scale.ChanceOf(0.95).ShouldBeGreaterThan(scale.ChanceOf(0.55));
        scale.ChanceOf(0.55).ShouldBe(0.5, 0.15);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_ends_stay_chances(double certainty)
    {
        var scale = ChanceScale.Fit([new(certainty, true), new(certainty, false)], Level, certainty, _rules);

        scale.ChanceOf(certainty).ShouldBeInRange(0, 1);
        double.IsFinite(scale.ChanceOf(certainty)).ShouldBeTrue();
    }

    private static ChanceScale Fit(IReadOnlyCollection<JudgedFind> judged) => ChanceScale.Fit(judged, Level, Measured, _rules);

    private static IEnumerable<JudgedFind> Draw(Random chance, double power, int count) =>
        Enumerable.Range(0, count)
            .Select(_ => Level + ((1 - Level) * chance.NextDouble()))
            .Select(certainty => new JudgedFind(certainty, chance.NextDouble() < Math.Pow(certainty, power)));
}
