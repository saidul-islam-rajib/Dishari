using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Infrastructure.Rules;

internal sealed class PaperFile : IPaperCatalog
{
    private const string Resource = "papers.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Dictionary<string, PaperKind> _papers;
    private readonly HashSet<string> _withHelmet;
    private readonly HashSet<string> _titles;

    public PaperFile()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        var content = JsonSerializer.Deserialize<Content>(stream, _format)!;
        Papers = content.Papers;
        Vehicles =
        [
            .. content.Vehicles.Select(vehicle => new VehicleNeeds(
                vehicle.Key, vehicle.Seats, IsOffered: true, [.. vehicle.Papers.Select(paper => new PaperNeed(paper))])),
        ];
        Refusals = content.Refusals;
        Proof = content.Papers.Single(paper => paper.Key == content.Proof);
        Face = content.Papers.Single(paper => paper.Key == content.Face);
        WorkPhotoRefusals = content.WorkPhotoRefusals;
        _withHelmet = [.. content.Vehicles.Where(vehicle => vehicle.NeedsHelmet).Select(vehicle => vehicle.Key)];
        _titles = new HashSet<string>(content.NameTitles, StringComparer.OrdinalIgnoreCase);
        _papers = content.Papers.ToDictionary(paper => paper.Key);
    }

    public IReadOnlyList<PaperKind> Papers { get; }

    public IReadOnlyList<VehicleNeeds> Vehicles { get; }

    public IReadOnlyList<RefusalReason> Refusals { get; }

    public PaperKind Proof { get; }

    public PaperKind Face { get; }

    public IReadOnlyList<WorkPhotoRefusal> WorkPhotoRefusals { get; }

    public PaperKind? Find(string? key) => key is null ? null : _papers.GetValueOrDefault(key);

    public bool NeedsHelmet(string? vehicle) => vehicle is not null && _withHelmet.Contains(vehicle);

    public string FirstNameOf(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.FirstOrDefault(word => !_titles.Contains(word.TrimEnd('.'))) ?? words.FirstOrDefault() ?? string.Empty;
    }

    private sealed record Content(
        string Proof,
        string Face,
        IReadOnlyList<string> NameTitles,
        IReadOnlyList<PaperKind> Papers,
        IReadOnlyList<Vehicle> Vehicles,
        IReadOnlyList<RefusalReason> Refusals,
        IReadOnlyList<WorkPhotoRefusal> WorkPhotoRefusals);

    private sealed record Vehicle(string Key, int Seats, bool NeedsHelmet, IReadOnlyList<string> Papers);
}
