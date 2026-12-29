using Platform.Application;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed class DangerLife(DangerWork work, DangerViewers viewers)
{
    public async Task<Result<DangerView>> ChangeAsync(
        Guid id,
        int version,
        string? reason,
        Func<Danger, KnownDangerType, DangerStamp, Result<Unit>> change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        var found = await work.FindAsync(id, version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<DangerView>(found.Errors);
        }

        var type = await work.TypeOfAsync(found.Value, cancellationToken);

        if (!type.Succeeded)
        {
            return Result.Failure<DangerView>(type.Errors);
        }

        var changed = change(found.Value, type.Value, work.Stamp(reason));
        return changed.Succeeded
            ? (await viewers.CreateAsync(cancellationToken)).Show(found.Value)
            : Result.Failure<DangerView>(changed.Errors);
    }
}

public sealed record RepairDanger(Guid Id, int Version, string? Reason) : ICommand<DangerView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("dangers.repair", Id.ToString(), Reason);
}

public sealed class RepairDangerHandler(DangerLife life) : IRequestHandler<RepairDanger, DangerView>
{
    public Task<Result<DangerView>> HandleAsync(RepairDanger request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return life.ChangeAsync(
            request.Id,
            request.Version,
            request.Reason,
            (danger, type, stamp) => danger.Repair(type.Definition, stamp),
            cancellationToken);
    }
}

public sealed record FillDanger(Guid Id, int Version, bool Filled, string? Reason) : ICommand<DangerView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new(Filled ? "dangers.fill" : "dangers.washed_out", Id.ToString(), Reason);
}

public sealed class FillDangerHandler(DangerLife life) : IRequestHandler<FillDanger, DangerView>
{
    public Task<Result<DangerView>> HandleAsync(FillDanger request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return life.ChangeAsync(
            request.Id,
            request.Version,
            request.Reason,
            (danger, type, stamp) => danger.Fill(request.Filled, type.Definition, stamp),
            cancellationToken);
    }
}

public sealed record ConfirmDanger(Guid Id, int Version, string? Reason) : ICommand<DangerView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("dangers.confirm", Id.ToString(), Reason);
}

public sealed class ConfirmDangerHandler(DangerLife life) : IRequestHandler<ConfirmDanger, DangerView>
{
    public Task<Result<DangerView>> HandleAsync(ConfirmDanger request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return life.ChangeAsync(
            request.Id,
            request.Version,
            request.Reason,
            (danger, type, stamp) => danger.Confirm(type.State, stamp),
            cancellationToken);
    }
}
