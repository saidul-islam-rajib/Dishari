using System.Security.Cryptography;
using System.Text.Json;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.HoleMap;

public sealed record DangerForPhone(
    Guid Id,
    string Type,
    double Latitude,
    double Longitude,
    int? Direction,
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
            details.Road,
            details.Height,
            details.NeedsRoadMatch,
            details.Size?.DepthCm,
            details.Size?.SharpEdge ?? false,
            danger.EndsAt);
    }
}

public sealed record MapCellCopy(string Key, string Version, IReadOnlyList<DangerForPhone> Dangers)
{
    public static MapCellCopy Create(string key, IEnumerable<DangerForPhone> dangers)
    {
        DangerForPhone[] ordered = [.. dangers.OrderBy(danger => danger.Id)];
        return new MapCellCopy(key, ContentVersion.Of(ordered), ordered);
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
        IReadOnlyList<DangerTypeView> types,
        IReadOnlyList<ConditionForPhone> conditions)
    {
        ArgumentNullException.ThrowIfNull(limits);

        foreach (var cell in dangers.GroupBy(
            danger => MapCell.KeyOf(new Place(danger.Latitude, danger.Longitude), limits.CellDegrees)))
        {
            _cells[cell.Key] = MapCellCopy.Create(cell.Key, cell);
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
