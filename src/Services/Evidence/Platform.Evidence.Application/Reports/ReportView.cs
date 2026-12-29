using Platform.Dangers;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Reports;

public sealed record ReportFileView(Guid Id, FileKind? Kind, UploadState? State, string? Refusal, bool Hidden);

public sealed record ReportView(
    Guid Id,
    string Type,
    Place Place,
    double? AccuracyMetres,
    int? Direction,
    RoadHeight Height,
    string? Note,
    DateTimeOffset SeenAt,
    DateTimeOffset SentAt,
    ReportState State,
    IReadOnlyList<ReportFileView> Files)
{
    public static ReportView Of(Report report, IReadOnlyCollection<Upload> files)
    {
        ArgumentNullException.ThrowIfNull(report);
        var sighting = report.Sighting;
        return new ReportView(
            report.Id.Value,
            sighting.Type,
            new Place(sighting.Latitude, sighting.Longitude),
            sighting.AccuracyMetres,
            sighting.Direction,
            sighting.Height,
            sighting.Note,
            sighting.SeenAt,
            report.SentAt,
            report.State,
            [.. report.Files.Select(id => Show(id, FindOwn(report, id, files)))]);
    }

    private static Upload? FindOwn(Report report, Guid id, IEnumerable<Upload> files) =>
        files.SingleOrDefault(file => file.Id.Value == id && file.OwnerId == report.ReporterId);

    private static ReportFileView Show(Guid id, Upload? file) =>
        new(id, file?.Plan.Kind, file?.State, file?.Refusal, file?.HiddenAt is not null);
}
