using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Application.Training;

public sealed record PackedPicture(
    string File, RoadSide Side, string Light, string Weather, IReadOnlyList<string> Hindrances, IReadOnlyList<MarkedBox> Boxes);

public sealed record PackedSet(int Number, DateTimeOffset MadeAt, SetNames Names, IReadOnlyList<PackedPicture> Pictures);

public sealed class SetPackage(IFileStore files)
{
    public const string Kind = "application/zip";
    public const string Facts = "set.json";
    public const string Folder = "pictures/";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public async Task WriteAsync(SetDownload set, Stream target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(set);
        await using var zip = await ZipArchive.CreateAsync(target, ZipArchiveMode.Create, leaveOpen: true, null, cancellationToken);
        var packed = new List<PackedPicture>(set.Files.Count);

        foreach (var file in set.Files)
        {
            await using var opened = await files.OpenAsync(FilePlace.Checked, file.FileKey, null, cancellationToken);

            if (opened is null)
            {
                continue;
            }

            var name = Folder + file.Id;
            await using var entry = await zip.CreateEntry(name, CompressionLevel.NoCompression).OpenAsync(cancellationToken);
            await opened.Content.CopyToAsync(entry, cancellationToken);
            packed.Add(new PackedPicture(
                name, file.Side, file.Marking.Light!, file.Marking.Weather!, file.Marking.Hindrances, file.Marking.Boxes));
        }

        await using var facts = await zip.CreateEntry(Facts).OpenAsync(cancellationToken);
        await JsonSerializer.SerializeAsync(facts, new PackedSet(set.Number, set.MadeAt, set.Names, packed), _format, cancellationToken);
    }
}
