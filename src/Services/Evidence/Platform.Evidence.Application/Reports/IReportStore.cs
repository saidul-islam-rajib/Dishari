using Platform.Evidence.Domain.Finds;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Reports;

public interface IReportStore
{
    Task<Report?> FindAsync(ReportId id, CancellationToken cancellationToken);

    Task WaitForTurnAsync(Guid reporterId, CancellationToken cancellationToken);

    Task WaitForPlaceAsync(PlaceBox box, CancellationToken cancellationToken);

    Task<IReadOnlyList<Report>> ListOpenHolesAsync(PlaceBox box, CancellationToken cancellationToken);

    Task<IReadOnlyList<Report>> ListJoinedAsync(ReportId lead, CancellationToken cancellationToken);

    Task<IReadOnlyList<DateTimeOffset>> ListTimesAsync(Guid reporterId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<bool> UsesAnyAsync(IReadOnlyCollection<Guid> files, CancellationToken cancellationToken);

    Task<IReadOnlyList<Upload>> ListFilesAsync(IReadOnlyCollection<Guid> files, CancellationToken cancellationToken);

    Task<IReadOnlyList<Report>> ListOfAsync(Guid reporterId, Guid? after, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<Report>> ListUnansweredAsync(Guid reporterId, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<JudgedFind>> ListJudgedAsync(int model, CancellationToken cancellationToken);

    Task ForgetReporterAsync(Guid reporterId, CancellationToken cancellationToken);

    void Add(Report report);
}
