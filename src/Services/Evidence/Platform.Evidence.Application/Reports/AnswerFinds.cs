using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Application.Reports;

public sealed record ListOwnFinds : IQuery<IReadOnlyList<ReportView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RecordRides);
}

public sealed class ListOwnFindsHandler(IReportStore reports, ISettings settings, ICurrentUser user)
    : IRequestHandler<ListOwnFinds, IReadOnlyList<ReportView>>
{
    public async Task<Result<IReadOnlyList<ReportView>>> HandleAsync(ListOwnFinds request, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);

        if (!values.Switch(EvidenceSettings.AskAfterRides))
        {
            return Result.Success<IReadOnlyList<ReportView>>([]);
        }

        var open = await reports.ListUnansweredAsync(
            user.AccountId!.Value, values.WholeNumber(EvidenceSettings.FindsAsked), cancellationToken);
        return Result.Success(await ReportView.ShowAsync(open, reports, cancellationToken));
    }
}

public sealed record AnswerFind(Guid Id, FindAnswer? Answer) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RecordRides);

    public AuditSubject Audit => new("finds.answer", Id.ToString(), null) { NeedsReason = false };
}

public sealed class AnswerFindValidator : AbstractValidator<AnswerFind>
{
    public AnswerFindValidator() =>
        RuleFor(request => request.Answer).Cascade(CascadeMode.Stop)
            .NotNull().WithErrorCode(RequestErrorCodes.Required)
            .IsInEnum().WithErrorCode(RequestErrorCodes.OutOfRange);
}

public sealed class AnswerFindHandler(IReportStore reports, ICurrentUser user) : IRequestHandler<AnswerFind, Unit>
{
    public async Task<Result<Unit>> HandleAsync(AnswerFind request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Id != Guid.Empty
            && await reports.FindAsync(new ReportId(request.Id), cancellationToken) is { Find: not null } report
            && report.ReporterId == user.AccountId
                ? report.TakeAnswer(request.Answer!.Value)
                : new Error(ReportErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}
