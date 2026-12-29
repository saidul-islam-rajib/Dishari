using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record UndoDangerChange(Guid Id, int Version, string? Reason) : ICommand<DangerView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("dangers.undo", Id.ToString(), Reason);
}

public sealed class UndoDangerChangeHandler(IDangerStore dangers, DangerWork work, DangerViewers viewers)
    : IRequestHandler<UndoDangerChange, DangerView>
{
    public async Task<Result<DangerView>> HandleAsync(UndoDangerChange request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await work.FindAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<DangerView>(found.Errors);
        }

        var last = await dangers.FindChangeAsync(found.Value.Id, request.Version, cancellationToken);

        if (last is null || last.Kind == DangerChangeKind.Undone)
        {
            return new Error(DangerErrorCodes.NothingToUndo, ErrorKind.Conflict);
        }

        var stamp = work.Stamp(request.Reason);

        foreach (var change in await dangers.ListOperationAsync(last.Operation, cancellationToken))
        {
            var danger = await dangers.FindAsync(change.DangerId, cancellationToken);

            if (danger!.Version != change.Version)
            {
                return new Error(DangerErrorCodes.ChangedLater, ErrorKind.Conflict);
            }

            var before = await dangers.FindChangeAsync(change.DangerId, change.Version - 1, cancellationToken);
            danger.Restore(before?.Facts, stamp);
        }

        return (await viewers.CreateAsync(cancellationToken)).Show(found.Value);
    }
}
