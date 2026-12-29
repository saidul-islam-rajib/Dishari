using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Viewing;

namespace Platform.Evidence.Application.Files;

public sealed record StoppedViewer(Guid AccountId, DateTimeOffset StoppedAt, DateTimeOffset EndsAt, bool MayDecide)
    : IPersonRecord;

public sealed class ViewStop(ISettings settings, TimeProvider clock)
{
    public async Task<TimeSpan> ReadLengthAsync(CancellationToken cancellationToken) =>
        TimeSpan.FromHours((await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.ViewStopHours));

    public DateTimeOffset Now => clock.GetUtcNow();
}

public sealed record ListStoppedViewers : IQuery<IReadOnlyList<StoppedViewer>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);
}

public sealed class ListStoppedViewersHandler(IViewStore views, ViewStop stop, ICurrentUser user)
    : IRequestHandler<ListStoppedViewers, IReadOnlyList<StoppedViewer>>
{
    public async Task<Result<IReadOnlyList<StoppedViewer>>> HandleAsync(
        ListStoppedViewers request, CancellationToken cancellationToken)
    {
        var length = await stop.ReadLengthAsync(cancellationToken);
        var stopped = await views.ListStoppedAsync(stop.Now - length, cancellationToken);
        return Result.Success<IReadOnlyList<StoppedViewer>>([.. stopped.Select(viewer => Show(viewer, length))]);
    }

    private StoppedViewer Show(StaffViewer viewer, TimeSpan length)
    {
        var since = viewer.StoppedAt!.Value;
        return new StoppedViewer(viewer.AccountId, since, since + length, viewer.AccountId != user.AccountId);
    }
}

public sealed record EndViewStop(Guid AccountId, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);

    public AuditSubject Audit => new("uploads.viewing_resumed", AccountId.ToString(), Reason);
}

public sealed class EndViewStopValidator : AbstractValidator<EndViewStop>
{
    public EndViewStopValidator() =>
        RuleFor(request => request.Reason).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
}

public sealed class EndViewStopHandler(IViewStore views, ViewStop stop, ICurrentUser user)
    : IRequestHandler<EndViewStop, Unit>
{
    public async Task<Result<Unit>> HandleAsync(EndViewStop request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.AccountId == user.AccountId)
        {
            return new Error(MisuseErrorCodes.OwnAccount, ErrorKind.Forbidden, "accountId");
        }

        await views.WaitForTurnAsync(request.AccountId, cancellationToken);
        var length = await stop.ReadLengthAsync(cancellationToken);
        var viewer = await views.FindViewerAsync(request.AccountId, cancellationToken);

        if (viewer?.FindWait(stop.Now, length) is null)
        {
            return new Error(UploadErrorCodes.NotStopped, ErrorKind.Conflict, "accountId");
        }

        viewer.Resume(stop.Now);
        return Unit.Value;
    }
}
