using Platform.Dangers;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Application.Training;

public sealed class ReviewLessons(IReportStore reports, TrainingLine line)
{
    public async Task AddAsync(Report lead, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lead);

        if (lead.State is not (ReportState.Approved or ReportState.Rejected))
        {
            return;
        }

        foreach (var report in (await reports.ListJoinedAsync(lead.Id, cancellationToken)).Prepend(lead))
        {
            if (report.Find is null)
            {
                continue;
            }

            var place = new Place(report.Sighting.Latitude, report.Sighting.Longitude);

            foreach (var file in report.Files)
            {
                await line.AddAsync(file, place, report.Sighting.SeenAt, cancellationToken);
            }
        }
    }
}
