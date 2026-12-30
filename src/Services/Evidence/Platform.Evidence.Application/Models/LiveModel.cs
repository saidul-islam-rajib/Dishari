using System.Globalization;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Models;

namespace Platform.Evidence.Application.Models;

public sealed record LiveModelView(int? Number, bool CanReturn, int? Before);

public sealed record ReadLiveModel : IQuery<LiveModelView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);
}

public sealed record PutModelLive(int Number, int? Instead, string? Reason) : ICommand<LiveModelView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);

    public AuditSubject Audit => new("models.put_live", Number.ToString(CultureInfo.InvariantCulture), Reason);
}

public sealed record ReturnToOldModel(int? Instead, string? Reason) : ICommand<LiveModelView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);

    public AuditSubject Audit => new("models.return", Instead?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, Reason);
}

public sealed record StopModel(int? Instead, string? Reason) : ICommand<LiveModelView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);

    public AuditSubject Audit => new("models.stop", Instead?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, Reason);
}

public sealed class LiveModelDesk(IModelStore models, IIdentifierSource identifiers, ICurrentUser user, TimeProvider clock)
{
    public async Task<Result<LiveModelView>> ChangeAsync(
        int? instead, Func<LiveModels, ChangeOf, Task<Result<LiveChange>>> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        await models.WaitForTurnAsync(cancellationToken);
        var changes = await models.ListChangesAsync(cancellationToken);
        var live = new LiveModels(changes);

        if (live.Now != instead)
        {
            return new Error(ModelErrorCodes.ChangedMeanwhile, ErrorKind.Conflict, "instead");
        }

        var changed = await change(live, new ChangeOf(identifiers.Next(), user.AccountId!.Value, clock.GetUtcNow()));

        if (!changed.Succeeded)
        {
            return Result.Failure<LiveModelView>(changed.Errors);
        }

        models.Add(changed.Value);
        return ViewOf(new LiveModels([.. changes, changed.Value]));
    }

    public async Task<LiveModelView> ReadAsync(CancellationToken cancellationToken) =>
        ViewOf(new LiveModels(await models.ListChangesAsync(cancellationToken)));

    private static LiveModelView ViewOf(LiveModels live) => new(live.Now, live.CanReturn, live.Before);
}

public sealed class ReadLiveModelHandler(LiveModelDesk desk) : IRequestHandler<ReadLiveModel, LiveModelView>
{
    public async Task<Result<LiveModelView>> HandleAsync(ReadLiveModel request, CancellationToken cancellationToken) =>
        await desk.ReadAsync(cancellationToken);
}

public sealed class PutModelLiveHandler(LiveModelDesk desk, IModelStore models) : IRequestHandler<PutModelLive, LiveModelView>
{
    public Task<Result<LiveModelView>> HandleAsync(PutModelLive request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return desk.ChangeAsync(
            request.Instead,
            async (live, by) =>
            {
                if (await models.FindAsync(request.Number, cancellationToken) is not { } next)
                {
                    return new Error(ModelErrorCodes.Unknown, ErrorKind.NotFound, "number");
                }

                var now = live.Now is { } number ? await models.FindAsync(number, cancellationToken) : null;
                Error[] faults = now?.Number == next.Number
                    ? []
                    : [.. ModelRules.Compare(next.Facts, now?.Facts).Select(fault => new Error(
                        fault.Code,
                        ErrorKind.Conflict,
                        "number",
                        fault.Condition is null ? null : new Dictionary<string, object> { ["condition"] = fault.Condition }))];
                return faults.Length > 0 ? Result.Failure<LiveChange>(faults) : live.PutLive(next.Number, by);
            },
            cancellationToken);
    }
}

public sealed class ReturnToOldModelHandler(LiveModelDesk desk) : IRequestHandler<ReturnToOldModel, LiveModelView>
{
    public Task<Result<LiveModelView>> HandleAsync(ReturnToOldModel request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return desk.ChangeAsync(request.Instead, (live, by) => Task.FromResult(live.Return(by)), cancellationToken);
    }
}

public sealed class StopModelHandler(LiveModelDesk desk) : IRequestHandler<StopModel, LiveModelView>
{
    public Task<Result<LiveModelView>> HandleAsync(StopModel request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return desk.ChangeAsync(request.Instead, (live, by) => Task.FromResult(live.Stop(by)), cancellationToken);
    }
}
