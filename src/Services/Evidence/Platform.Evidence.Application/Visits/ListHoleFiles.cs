using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;

namespace Platform.Evidence.Application.Visits;

public sealed record ListHoleFiles(Guid HoleId) : IQuery<IReadOnlyList<ReportFileView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class ListHoleFilesHandler(IHoleProofStore proof) : IRequestHandler<ListHoleFiles, IReadOnlyList<ReportFileView>>
{
    public async Task<Result<IReadOnlyList<ReportFileView>>> HandleAsync(ListHoleFiles request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var files = await proof.ListFilesAsync(request.HoleId, cancellationToken);
        return Result.Success<IReadOnlyList<ReportFileView>>(
            [.. files.OrderByDescending(file => file.Id.Value).Select(file => ReportFileView.Of(file.Id.Value, file))]);
    }
}
