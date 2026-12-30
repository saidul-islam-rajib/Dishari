using Platform.Dangers;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Reports;

public sealed record ReportFileView(Guid Id, FileKind? Kind, UploadState? State, string? Refusal, bool Hidden)
{
    public static ReportFileView Of(Guid id, Upload? file) =>
        new(id, file?.Plan.Kind, file?.State, file?.Refusal, file?.HiddenAt is not null);
}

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
    Guid? JoinedTo,
    IReadOnlyList<ReportFileView> Files,
    ModelFind? Find = null,
    FindAnswer? Answer = null)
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
            report.LeadId?.Value,
            [.. report.Files.Select(id => ReportFileView.Of(id, FindOwn(report, id, files)))],
            report.Find,
            report.Answer);
    }

    public static async Task<IReadOnlyList<ReportView>> ShowAsync(
        IReadOnlyCollection<Report> joined, IReportStore reports, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reports);
        var files = await reports.ListFilesAsync([.. joined.SelectMany(report => report.Files)], cancellationToken);
        return [.. joined.Select(report => Of(report, files))];
    }

    private static Upload? FindOwn(Report report, Guid id, IEnumerable<Upload> files) =>
        files.SingleOrDefault(file => file.Id.Value == id && file.OwnerId == report.ReporterId);
}
