using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Tests.Training;

public sealed class MarkRuleTests
{
    private static readonly MarkRules _rules = new(
        new MarkNames(Names("pothole", "shadow"), Names("day"), Names("dry"), Names("glare")), mostBoxes: 2, smallestSide: 0.01);

    private static readonly Marking _good = new(
        MarkingAnswer.Seen, [new MarkedBox("pothole", 0.1, 0.2, 0.3, 0.4)], "day", "dry", ["glare"]);

    private static readonly Marking _unsure = new(MarkingAnswer.CantTell, [], null, null, []);

    [Fact]
    public void Marks_that_follow_the_rules_are_kept()
    {
        _rules.Check(_good).Succeeded.ShouldBeTrue();
        _rules.Check(_good with { Boxes = [] }).Succeeded.ShouldBeTrue();
        _rules.Check(_good with { Boxes = [new MarkedBox("shadow", 0, 0, 1, 1)] }).Succeeded.ShouldBeTrue();
        _rules.Check(_good with { Boxes = [new MarkedBox("pothole", 0.7, 0.7, 0.3, 0.3)] }).Succeeded.ShouldBeTrue();
        _rules.Check(_unsure).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(-0.01, 0, 0.5, 0.5)]
    [InlineData(0, -0.01, 0.5, 0.5)]
    [InlineData(0.6, 0, 0.5, 0.5)]
    [InlineData(0, 0.6, 0.5, 0.5)]
    [InlineData(0, 0, 0.001, 0.5)]
    [InlineData(0, 0, 0.5, 0)]
    [InlineData(0.5, 0.5, -0.2, 0.2)]
    [InlineData(double.NaN, 0, 0.5, 0.5)]
    [InlineData(0, 0, double.PositiveInfinity, 0.5)]
    public void A_box_outside_the_picture_or_too_small_is_refused(double left, double top, double width, double height) =>
        CodesOf(_good with { Boxes = [new MarkedBox("pothole", left, top, width, height)] })
            .ShouldBe([TrainingErrorCodes.BoxOutside]);

    [Fact]
    public void Unknown_names_and_too_many_boxes_are_refused()
    {
        CodesOf(_good with { Boxes = [_good.Boxes[0] with { Type = "cat" }] }).ShouldBe([TrainingErrorCodes.UnknownName]);
        CodesOf(_good with { Light = null }).ShouldBe([TrainingErrorCodes.UnknownName]);
        CodesOf(_good with { Weather = "hail" }).ShouldBe([TrainingErrorCodes.UnknownName]);
        CodesOf(_good with { Hindrances = ["glare", "dust"] }).ShouldBe([TrainingErrorCodes.UnknownName]);
        CodesOf(_good with { Boxes = [_good.Boxes[0], _good.Boxes[0], _good.Boxes[0]] })
            .ShouldBe([TrainingErrorCodes.TooManyBoxes]);
        CodesOf(_unsure with { Boxes = _good.Boxes }).ShouldBe([TrainingErrorCodes.UnsureWithBoxes]);
    }

    [Fact]
    public void Two_markings_are_the_same_when_every_part_is()
    {
        _good.IsSameAs(_good with { Boxes = [_good.Boxes[0] with { }], Hindrances = ["glare"] }).ShouldBeTrue();
        _good.IsSameAs(null).ShouldBeFalse();
        _good.IsSameAs(_good with { Boxes = [] }).ShouldBeFalse();
        _good.IsSameAs(_good with { Hindrances = [] }).ShouldBeFalse();
        _good.IsSameAs(_unsure).ShouldBeFalse();
    }

    private static HashSet<string> Names(params string[] names) => [.. names];

    private static IEnumerable<string> CodesOf(Marking marking) => _rules.Check(marking).Errors.Select(error => error.Code);
}
