using Platform.Evidence.Domain.Models;

namespace Platform.Evidence.Tests.Models;

public sealed class ModelRuleTests
{
    private static readonly ModelFacts _live = ModelSamples.Facts([1], 0.8, ("light.day", 0.9), ("light.night", 0.7));

    [Fact]
    public void A_better_or_equal_model_and_the_first_one_have_no_faults()
    {
        ModelRules.Compare(_live, null).ShouldBeEmpty();
        ModelRules.Compare(_live, _live).ShouldBeEmpty();
        CodesOf(ModelSamples.Facts([2], 0.81, ("light.day", 0.86), ("light.night", 0.9))).ShouldBeEmpty();
    }

    [Fact]
    public void A_model_that_misses_more_or_scores_lower_is_refused()
    {
        CodesOf(ModelSamples.Facts([2], 0.79, ("light.day", 0.9), ("light.night", 0.7)))
            .ShouldBe([ModelErrorCodes.MissesMore, ModelErrorCodes.LowerScore]);
        var same = _live with { Scores = _live.Scores with { Total = new ModelAverage(0.7, 0.6, 0.8) } };
        CodesOf(same).ShouldBe([ModelErrorCodes.LowerScore]);
    }

    [Fact]
    public void More_false_warnings_are_refused_when_the_difference_is_clear()
    {
        CodesOf(WithRight(0.91)).ShouldBeEmpty();
        CodesOf(WithRight(0.89)).ShouldBe([ModelErrorCodes.MoreFalse]);
    }

    [Fact]
    public void One_condition_that_is_clearly_worse_or_missing_is_named()
    {
        ModelRules.Compare(ModelSamples.Facts([2], 0.9, ("light.day", 0.95), ("light.night", 0.6)), _live)
            .ShouldBe([new ModelFault(ModelErrorCodes.WorseCondition, "light.night")]);
        ModelRules.Compare(ModelSamples.Facts([2], 0.9, ("light.day", 0.95)), _live)
            .ShouldBe([new ModelFault(ModelErrorCodes.WorseCondition, "light.night")]);
    }

    [Fact]
    public void A_condition_with_too_few_holes_decides_nothing()
    {
        var few = _live with
        {
            Scores = _live.Scores with { Conditions = [.. _live.Scores.Conditions.Select(score => score with { Enough = false })] },
        };
        ModelRules.Compare(ModelSamples.Facts([2], 0.9), few).ShouldBeEmpty();
    }

    [Fact]
    public void Another_set_counts_only_when_the_live_model_was_scored_with_it_too()
    {
        var other = ModelSamples.Facts([2], 0.75, ("light.day", 0.9), ("light.night", 0.7)) with
        {
            Set = new ModelSet(2, new string('b', 64), []),
        };
        CodesOf(other).ShouldBe([ModelErrorCodes.NotCompared]);
        CodesOf(other with { Against = new ModelAgainst("another", _live.Scores) }).ShouldBe([ModelErrorCodes.NotCompared]);
        var weaker = ModelSamples.Facts([1], 0.7, ("light.day", 0.9)).Scores;
        CodesOf(other with { Against = new ModelAgainst(_live.Network.Sha256, weaker) }).ShouldBeEmpty();
        CodesOf(other with { Against = new ModelAgainst(_live.Network.Sha256, _live.Scores) })
            .ShouldBe([ModelErrorCodes.MissesMore, ModelErrorCodes.LowerScore]);
    }

    [Fact]
    public void A_model_without_a_score_never_goes_live()
    {
        var silent = _live with { Scores = _live.Scores with { Total = null } };
        ModelRules.Compare(silent, null).ShouldBe([new ModelFault(ModelErrorCodes.NotScored)]);
        CodesOf(_live with { Scores = _live.Scores with { All = new ModelScore(0, null, null, false) } })
            .ShouldBe([ModelErrorCodes.NotScored]);
    }

    private static IEnumerable<string> CodesOf(ModelFacts next) => ModelRules.Compare(next, _live).Select(fault => fault.Code);

    private static ModelFacts WithRight(double value) => _live with
    {
        Scores = _live.Scores with { All = _live.Scores.All with { Right = ModelSamples.Share(value) } },
    };
}
