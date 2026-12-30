using System.Security.Cryptography;
using System.Text.Json;
using Platform.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.HoleMap;

public sealed record DangerForPhone(
    Guid Id,
    string Type,
    double Latitude,
    double Longitude,
    int? Direction,
    RoadLane? Lane,
    RoadKind Road,
    RoadHeight Height,
    bool NeedsRoadMatch,
    int? DepthCm,
    bool SharpEdge,
    DateTimeOffset? EndsAt)
{
    public static DangerForPhone From(Danger danger, string type)
    {
        ArgumentNullException.ThrowIfNull(danger);
        var details = danger.Facts.Details;
        return new DangerForPhone(
            danger.Id.Value,
            type,
            danger.Latitude,
            danger.Longitude,
            details.Direction,
            details.Lane,
            details.Road,
            details.Height,
            details.NeedsRoadMatch,
            details.Size?.DepthCm,
            details.Size?.SharpEdge ?? false,
            danger.EndsAt);
    }
}

public sealed record RoadForPhone(
    Guid Id,
    RoadKind Road,
    RoadHeight Height,
    IReadOnlyList<Place> Points,
    RoadLanes? Lanes,
    string? Name)
{
    public static RoadForPhone From(RoadLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return new RoadForPhone(line.Id.Value, line.Road, line.Height, line.Points, line.Lanes, line.Name);
    }
}

public sealed record LandmarkForPhone(Guid Id, string Name, double Latitude, double Longitude)
{
    public static LandmarkForPhone From(Landmark landmark)
    {
        ArgumentNullException.ThrowIfNull(landmark);
        return new LandmarkForPhone(landmark.Id.Value, landmark.Name, landmark.Latitude, landmark.Longitude);
    }
}

public sealed record MapCellCopy(
    string Key,
    string Version,
    IReadOnlyList<DangerForPhone> Dangers,
    IReadOnlyList<RoadForPhone> Roads,
    IReadOnlyList<LandmarkForPhone> Landmarks)
{
    public static MapCellCopy Create(
        string key,
        IEnumerable<DangerForPhone> dangers,
        IEnumerable<RoadForPhone> roads,
        IEnumerable<LandmarkForPhone> landmarks)
    {
        DangerForPhone[] orderedDangers = [.. dangers.OrderBy(danger => danger.Id)];
        RoadForPhone[] orderedRoads = [.. roads.OrderBy(road => road.Id)];
        LandmarkForPhone[] orderedLandmarks = [.. landmarks.OrderBy(landmark => landmark.Id)];
        return new MapCellCopy(
            key,
            ContentVersion.Of(new { orderedDangers, orderedRoads, orderedLandmarks }),
            orderedDangers,
            orderedRoads,
            orderedLandmarks);
    }
}

public static class ContentVersion
{
    private const int Length = 16;

    public static string Of<T>(T content) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content)))[..Length];
}

public sealed record MapCellVersion(string Key, string Version);

public sealed record ConditionForPhone(string Key, DateTimeOffset EndsAt);

public sealed record HoleMapIndex(
    double CellDegrees,
    IReadOnlyList<Place> Area,
    string Types,
    IReadOnlyList<ConditionForPhone> Conditions,
    IReadOnlyList<MapCellVersion> Cells);

public sealed class HoleMapCopy
{
    private readonly SortedDictionary<string, MapCellCopy> _cells = new(StringComparer.Ordinal);

    public HoleMapCopy(
        HoleMapLimits limits,
        IEnumerable<DangerForPhone> dangers,
        IEnumerable<RoadLine> roads,
        IEnumerable<Landmark> landmarks,
        IReadOnlyList<DangerTypeView> types,
        IReadOnlyList<ConditionForPhone> conditions)
    {
        ArgumentNullException.ThrowIfNull(limits);

        var dangersByCell = dangers.ToLookup(
            danger => MapCell.KeyOf(new Place(danger.Latitude, danger.Longitude), limits.CellDegrees));
        var roadsByCell = roads
            .SelectMany(line => line.CellsOf(limits.CellDegrees).Select(key => (Key: key, Road: RoadForPhone.From(line))))
            .ToLookup(found => found.Key, found => found.Road);

        var landmarksByCell = landmarks.ToLookup(
            landmark => MapCell.KeyOf(landmark.Position, limits.CellDegrees), LandmarkForPhone.From);

        foreach (var key in dangersByCell.Select(cell => cell.Key)
            .Union(roadsByCell.Select(cell => cell.Key))
            .Union(landmarksByCell.Select(cell => cell.Key)))
        {
            _cells[key] = MapCellCopy.Create(key, dangersByCell[key], roadsByCell[key], landmarksByCell[key]);
        }

        Index = new HoleMapIndex(
            limits.CellDegrees,
            limits.Area,
            ContentVersion.Of(types),
            conditions,
            [.. _cells.Values.Select(cell => new MapCellVersion(cell.Key, cell.Version))]);
    }

    public HoleMapIndex Index { get; }

    public IReadOnlyList<MapCellCopy> Find(IEnumerable<string> keys) =>
        [.. keys.Distinct().Select(key => _cells.GetValueOrDefault(key)).OfType<MapCellCopy>()];
}
