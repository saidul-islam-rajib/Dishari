using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Tests.Training;

public sealed class AgreementTests
{
    private static readonly Agreement _agreement = new(LeastOverlap: 0.5);
    private static readonly MarkedBox _hole = new("pothole", 0.2, 0.2, 0.2, 0.2);
    private static readonly MarkedBox _far = new("pothole", 0.7, 0.7, 0.2, 0.2);

    [Fact]
    public void Boxes_a_little_apart_agree_and_boxes_far_apart_do_not()
    {
        _agreement.Holds(See(_hole), See(_hole with { Left = 0.22, Top = 0.21 })).ShouldBeTrue();
        _agreement.Holds(See(_hole), See(_hole with { Left = 0.35 })).ShouldBeFalse();
        _agreement.Holds(See(_hole), See(_far)).ShouldBeFalse();
    }

    [Fact]
    public void Another_type_number_light_weather_or_answer_does_not_agree()
    {
        _agreement.Holds(See(_hole), See(_hole with { Type = "shadow" })).ShouldBeFalse();
        _agreement.Holds(See(_hole), See(_hole, _far)).ShouldBeFalse();
        _agreement.Holds(See(), See(_hole)).ShouldBeFalse();
        _agreement.Holds(See(_hole), See(_hole) with { Light = "night" }).ShouldBeFalse();
        _agreement.Holds(See(_hole), See(_hole) with { Weather = "rain" }).ShouldBeFalse();
        _agreement.Holds(See(), new Marking(MarkingAnswer.CantTell, [], null, null, [])).ShouldBeFalse();
    }

    [Fact]
    public void Order_and_hindrances_do_not_matter()
    {
        _agreement.Holds(See(_hole, _far), See(_far, _hole) with { Hindrances = ["glare"] }).ShouldBeTrue();
        _agreement.Holds(See(), See()).ShouldBeTrue();
    }

    [Fact]
    public void One_box_is_the_partner_of_one_box_only() =>
        _agreement.Holds(See(_hole, _hole with { Left = 0.21 }), See(_hole, _far)).ShouldBeFalse();

    [Fact]
    public void The_overlap_is_the_shared_part_of_both_together()
    {
        Agreement.OverlapOf(_hole, _hole).ShouldBe(1, 1e-9);
        Agreement.OverlapOf(_hole, _hole with { Left = 0.3 }).ShouldBe(1 / 3d, 1e-9);
        Agreement.OverlapOf(_hole, _far).ShouldBe(0);
    }

    private static Marking See(params MarkedBox[] boxes) => new(MarkingAnswer.Seen, boxes, "day", "dry", []);
}
