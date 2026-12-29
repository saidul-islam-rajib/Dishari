using FluentValidation;
using Platform.Application;
using Platform.Domain;

namespace Platform.Evidence.Application.Reports;

public sealed record ListOwnReports(Guid? After, int? Size) : IQuery<Page<ReportView>>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class ListOwnReportsValidator : AbstractValidator<ListOwnReports>
{
    public ListOwnReportsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListOwnReportsHandler(IReportStore reports, ICurrentUser user)
    : IRequestHandler<ListOwnReports, Page<ReportView>>
{
    public async Task<Result<Page<ReportView>>> HandleAsync(ListOwnReports request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var own = await reports.ListOfAsync(user.AccountId!.Value, request.After, size + 1, cancellationToken);
        var files = await reports.ListFilesAsync([.. own.SelectMany(report => report.Files)], cancellationToken);
        return own.Select(report => ReportView.Of(report, files)).ToPage(size);
    }
}
