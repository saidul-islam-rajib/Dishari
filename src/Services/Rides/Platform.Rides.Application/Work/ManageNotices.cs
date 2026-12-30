using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Areas;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Work;

public sealed record NoticeForTeam(Guid Id, string Text, IReadOnlyList<Place> Corners, DateTimeOffset Until)
{
    internal static NoticeForTeam Of(RiskNotice notice) => new(notice.Id.Value, notice.Text, notice.Corners, notice.Until);
}

public sealed record ListNotices : IQuery<IReadOnlyList<NoticeForTeam>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.WarnRiders);
}

public sealed class ListNoticesHandler(IWorkStore store, TimeProvider clock) : IRequestHandler<ListNotices, IReadOnlyList<NoticeForTeam>>
{
    public async Task<Result<IReadOnlyList<NoticeForTeam>>> HandleAsync(ListNotices request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<NoticeForTeam>>(
            [.. (await store.ListNoticesAsync(clock.GetUtcNow(), cancellationToken)).Select(NoticeForTeam.Of)]);
}

public sealed record AddNotice(Guid Id, string? Text, IReadOnlyList<Place>? Corners, DateTimeOffset Until, string? Reason)
    : ICommand<NoticeForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.WarnRiders);

    public AuditSubject Audit => new("ride_notices.add", Id.ToString(), Reason);
}

public sealed class AddNoticeValidator : AbstractValidator<AddNotice>
{
    private const int LongestText = 200;
    private const int MostDays = 90;

    public AddNoticeValidator(TimeProvider clock)
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Text).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Corners).MustBeBorder();
        RuleFor(request => request.Until)
            .Must(until => until > clock.GetUtcNow() && until <= clock.GetUtcNow().AddDays(MostDays))
            .WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class AddNoticeHandler(IWorkStore store) : IRequestHandler<AddNotice, NoticeForTeam>
{
    public async Task<Result<NoticeForTeam>> HandleAsync(AddNotice request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new RiskNoticeId(request.Id);

        if (await store.FindNoticeAsync(id, cancellationToken) is { } known)
        {
            return NoticeForTeam.Of(known);
        }

        var notice = new RiskNotice(id, request.Text!.Trim(), request.Corners!, request.Until.ToUniversalTime());
        store.Add(notice);
        return NoticeForTeam.Of(notice);
    }
}

public sealed record EndNotice(Guid Id, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.WarnRiders);

    public AuditSubject Audit => new("ride_notices.end", Id.ToString(), Reason);
}

public sealed class EndNoticeHandler(IWorkStore store, TimeProvider clock) : IRequestHandler<EndNotice, Unit>
{
    public async Task<Result<Unit>> HandleAsync(EndNotice request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await store.FindNoticeAsync(new RiskNoticeId(request.Id), cancellationToken) is not { } notice)
        {
            return new Error(WorkErrorCodes.UnknownNotice, ErrorKind.NotFound, "id");
        }

        notice.End(clock.GetUtcNow());
        return Unit.Value;
    }
}
