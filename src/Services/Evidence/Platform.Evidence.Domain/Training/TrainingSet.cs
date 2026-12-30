using System.Security.Cryptography;
using System.Text;
using Platform.Domain;

namespace Platform.Evidence.Domain.Training;

public readonly record struct TrainingSetId(Guid Value) : IEntityId<TrainingSetId>
{
    public static TrainingSetId From(Guid value) => new(value);
}

public sealed record SideCount(string Name, int Learning, int Tuning, int Hidden)
{
    public static SideCount Of(string name, IEnumerable<RoadSide> sides)
    {
        var found = sides.CountBy(side => side).ToDictionary();
        return new SideCount(
            name,
            found.GetValueOrDefault(RoadSide.Learning),
            found.GetValueOrDefault(RoadSide.Tuning),
            found.GetValueOrDefault(RoadSide.Hidden));
    }

    public bool IsRare(int fewest) => Math.Min(Learning, Math.Min(Tuning, Hidden)) < fewest;
}

public sealed record SetNames(
    IReadOnlyList<string> Dangers,
    IReadOnlyList<string> Lookalikes,
    IReadOnlyList<string> Lights,
    IReadOnlyList<string> Weathers,
    IReadOnlyList<string> Hindrances);

public sealed record SetCounts(
    SideCount Pictures,
    SideCount Empty,
    IReadOnlyList<SideCount> Types,
    IReadOnlyList<SideCount> Lights,
    IReadOnlyList<SideCount> Weathers,
    IReadOnlyList<SideCount> Hindrances);

public sealed class SetPicture(Guid setId, Guid pictureId, Guid senderId, RoadSide side, Marking marking)
{
    public Guid SetId { get; private set; } = setId;

    public Guid PictureId { get; private set; } = pictureId;

    public Guid SenderId { get; private set; } = senderId;

    public RoadSide Side { get; private set; } = side;

    public Marking Marking { get; private set; } = marking;
}

public sealed class TrainingSet : AggregateRoot<TrainingSetId>
{
    public TrainingSet(
        TrainingSetId id, int number, SetNames names, IReadOnlyCollection<SetPicture> pictures, Guid madeBy, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(pictures);
        Number = number;
        Names = names;
        MadeBy = madeBy;
        MadeAt = now;
        Fingerprint = FingerprintOf(names, pictures);
        Counts = Count(names, pictures);
    }

    private TrainingSet()
    {
    }

    public int Number { get; private set; }

    public SetNames Names { get; private set; } = null!;

    public SetCounts Counts { get; private set; } = null!;

    public string Fingerprint { get; private set; } = null!;

    public Guid MadeBy { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public static string FingerprintOf(SetNames names, IReadOnlyCollection<SetPicture> pictures)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(pictures);
        var text = new StringBuilder().AppendJoin(',', names.Dangers).Append('|').AppendJoin(',', names.Lookalikes);

        foreach (var picture in pictures.OrderBy(picture => picture.PictureId))
        {
            var marking = picture.Marking;
            text.Append('|').Append(picture.PictureId).Append(picture.Side).Append(marking.Light).Append(',').Append(marking.Weather)
                .Append(',').AppendJoin(',', marking.Hindrances.Order(StringComparer.Ordinal))
                .AppendJoin(';', marking.Boxes.Select(box => FormattableString.Invariant(
                    $"{box.Type} {box.Left:R} {box.Top:R} {box.Width:R} {box.Height:R}")));
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static SetCounts Count(SetNames names, IReadOnlyCollection<SetPicture> pictures) => new(
        SideCount.Of("pictures", pictures.Select(picture => picture.Side)),
        SideCount.Of("empty", pictures.Where(picture => picture.Marking.Boxes.Count == 0).Select(picture => picture.Side)),
        CountEach([.. names.Dangers, .. names.Lookalikes], pictures, (marking, name) => marking.Boxes.Count(box => box.Type == name)),
        CountEach(names.Lights, pictures, (marking, name) => marking.Light == name ? 1 : 0),
        CountEach(names.Weathers, pictures, (marking, name) => marking.Weather == name ? 1 : 0),
        CountEach(names.Hindrances, pictures, (marking, name) => marking.Hindrances.Contains(name) ? 1 : 0));

    private static SideCount[] CountEach(
        IReadOnlyList<string> names, IReadOnlyCollection<SetPicture> pictures, Func<Marking, string, int> times) =>
        [.. names.Select(name => SideCount.Of(
            name, pictures.SelectMany(picture => Enumerable.Repeat(picture.Side, times(picture.Marking, name)))))];
}
