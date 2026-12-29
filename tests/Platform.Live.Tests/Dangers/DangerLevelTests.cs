using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Infrastructure.Dangers;
using Platform.Live.Infrastructure.DangerTypes;

namespace Platform.Live.Tests.Dangers;

public sealed class DangerLevelTests
{
    private const int Limit = 5;

    private static readonly DangerRules _rules = DangerRuleFile.Read();

    [Theory]
    [InlineData(4, false, DangerLevel.Ignorable)]
    [InlineData(5, false, DangerLevel.Serious)]
    [InlineData(6, false, DangerLevel.Serious)]
    [InlineData(1, true, DangerLevel.Serious)]
    [InlineData(null, true, DangerLevel.Serious)]
    public void The_depth_or_a_sharp_edge_decides(int? depth, bool sharp, DangerLevel expected) =>
        Create(new DangerSize(depth, null, null, sharp)).LevelFor(Limit).ShouldBe(expected);

    [Fact]
    public void A_new_limit_changes_the_level_of_a_saved_hole()
    {
        var hole = Create(new DangerSize(4, null, null, false));

        hole.LevelFor(5).ShouldBe(DangerLevel.Ignorable);
        hole.LevelFor(4).ShouldBe(DangerLevel.Serious);
    }

    [Theory]
    [InlineData(1, DangerLevel.Serious)]
    [InlineData(30, DangerLevel.Ignorable)]
    public void A_level_chosen_by_hand_wins_over_the_limit(int depth, DangerLevel chosen)
    {
        var hole = Create(new DangerSize(depth, null, null, false)) with { ChosenLevel = chosen };

        hole.LevelFor(1).ShouldBe(chosen);
        hole.LevelFor(30).ShouldBe(chosen);
    }

    [Fact]
    public void A_hole_of_unknown_depth_needs_a_level_chosen_by_hand()
    {
        var hole = Create(new DangerSize(null, 40, 60, false));

        Check(hole, "pothole").ShouldBe([DangerErrorCodes.LevelNeeded]);
        Check(hole with { ChosenLevel = DangerLevel.Ignorable }, "pothole").ShouldBeEmpty();
        Check(Create(new DangerSize(null, null, null, true)), "pothole").ShouldBeEmpty();
    }

    [Fact]
    public void A_type_without_a_size_always_warns()
    {
        var crossing = Create(null);

        crossing.LevelFor(30).ShouldBe(DangerLevel.Serious);
        Check(crossing, "rail_crossing").ShouldBeEmpty();
        Check(crossing with { ChosenLevel = DangerLevel.Ignorable }, "rail_crossing").ShouldBe([DangerErrorCodes.NoLevel]);
    }

    private static string[] Check(DangerDetails details, string type) =>
        [.. _rules.Check(details, new DangerTypeFile().All.Single(known => known.Key == type)).Errors.Select(error => error.Code)];

    private static DangerDetails Create(DangerSize? size) => new()
    {
        Type = "pothole",
        Place = new Place(23.78, 90.4),
        Size = size,
    };
}
