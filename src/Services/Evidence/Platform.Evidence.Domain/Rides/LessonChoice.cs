using System.Globalization;
using Platform.Dangers;
using Platform.Evidence.Domain.Viewing;

namespace Platform.Evidence.Domain.Rides;

public sealed record RideLesson(Guid PictureId, Guid VideoId, long AtMs, double Latitude, double Longitude)
{
    public Place Place => new(Latitude, Longitude);
}

public sealed record LessonArea(Place Middle, double Metres)
{
    private const char BetweenAreas = ';';
    private const char BetweenNumbers = ' ';
    private const int NumbersInArea = 3;

    public static IReadOnlyList<LessonArea> Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. text.Split(BetweenAreas, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(ReadOne)];
    }

    public bool Holds(Place place) => Middle.IsReal && Middle.MetresTo(place) <= Metres;

    private static LessonArea ReadOne(string text)
    {
        double[] numbers = [.. text.Split(BetweenNumbers, StringSplitOptions.RemoveEmptyEntries)
            .Select(part => double.TryParse(part, CultureInfo.InvariantCulture, out var number) ? number : double.NaN)];
        return numbers.Length == NumbersInArea
            ? new LessonArea(new Place(numbers[0], numbers[1]), numbers[2])
            : new LessonArea(new Place(double.NaN, double.NaN), 0);
    }
}

public sealed record LessonChoice(
    int MetresApart,
    int MostARide,
    double WorstAccuracyMetres,
    int FromHour,
    int ToHour,
    TimeZoneInfo Zone,
    IReadOnlyList<LessonArea> Areas)
{
    public bool Fits(TrackPoint point, DateTimeOffset time)
    {
        ArgumentNullException.ThrowIfNull(point);
        return !point.Pretended
            && point.AccuracyMetres <= WorstAccuracyMetres
            && IsWantedHour(time)
            && (Areas.Count == 0 || Areas.Any(area => area.Holds(new Place(point.Latitude, point.Longitude))));
    }

    private bool IsWantedHour(DateTimeOffset time) =>
        FromHour == ToHour
        || new NightHours(FromHour, ToHour).FindStart(TimeZoneInfo.ConvertTime(time, Zone)) is not null;
}

internal static class LessonPicker
{
    public static IReadOnlyList<RideLesson> Pick(Ride ride, LessonChoice choice, long longestGapMs, Func<Guid> nextId)
    {
        var track = new RideTrack(ride.Points, longestGapMs);
        RideLesson[] ofBumps = [.. ride.Bumps
            .SelectMany(bump => bump.Pictures.Select(picture => (bump.VideoId, picture.Id, Point: track.PointAt(picture.AtMs))))
            .Where(found => found.Point is { } point && choice.Fits(point, ride.TimeOf(point.AtMs)))
            .Select(found => Lesson(found.Id, found.VideoId!.Value, found.Point!))
            .OrderBy(lesson => lesson.AtMs)
            .Take(choice.MostARide)];
        var between = FindBetween(ride, choice, ofBumps, nextId);
        return [.. ofBumps.Concat(Thin(between, choice.MostARide - ofBumps.Length)).OrderBy(lesson => lesson.AtMs)];
    }

    private static List<RideLesson> FindBetween(
        Ride ride, LessonChoice choice, IReadOnlyList<RideLesson> ofBumps, Func<Guid> nextId)
    {
        var found = new List<RideLesson>();
        var bumps = new Queue<RideLesson>(ofBumps);
        Place? last = null;

        foreach (var point in ride.Points.OrderBy(point => point.AtMs))
        {
            while (bumps.TryPeek(out var bump) && bump.AtMs <= point.AtMs)
            {
                last = bumps.Dequeue().Place;
            }

            var place = new Place(point.Latitude, point.Longitude);

            if (ride.Parts.FirstOrDefault(part => part.Covers(point.AtMs)) is { } part
                && (last is null || last.MetresTo(place) >= choice.MetresApart)
                && choice.Fits(point, ride.TimeOf(point.AtMs)))
            {
                found.Add(Lesson(nextId(), part.UploadId, point));
                last = place;
            }
        }

        return found;
    }

    private static IEnumerable<RideLesson> Thin(List<RideLesson> lessons, int most) =>
        lessons.Count <= most
            ? lessons
            : Enumerable.Range(0, most).Select(number => lessons[(int)((long)number * lessons.Count / most)]);

    private static RideLesson Lesson(Guid id, Guid video, TrackPoint point) =>
        new(id, video, point.AtMs, point.Latitude, point.Longitude);
}
