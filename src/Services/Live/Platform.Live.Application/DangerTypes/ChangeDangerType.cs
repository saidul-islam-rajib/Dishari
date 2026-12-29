using Platform.Application;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.DangerTypes;

namespace Platform.Live.Application.DangerTypes;

public sealed record ChangeDangerType(
    string? Key,
    bool On,
    int? EndsAfterMinutes,
    int? RecheckAfterHours,
    int Version,
    string? Reason) : ICommand<DangerTypeForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangerTypes);

    public AuditSubject Audit => new(On ? "danger_types.change" : "danger_types.off", Key ?? string.Empty, Reason);
}

public sealed class ChangeDangerTypeHandler(DangerTypeReader types, IDangerTypeStore store)
    : IRequestHandler<ChangeDangerType, DangerTypeForTeam>
{
    public async Task<Result<DangerTypeForTeam>> HandleAsync(ChangeDangerType request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await types.FindAsync(request.Key, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<DangerTypeForTeam>(found.Errors);
        }

        var state = found.Value.State;

        if (state.Version != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        var isNew = state.Version == 0;
        var changed = state.Change(
            found.Value.Definition,
            new DangerTypeChoice(request.On, request.EndsAfterMinutes, request.RecheckAfterHours));

        if (!changed.Succeeded)
        {
            return Result.Failure<DangerTypeForTeam>(changed.Errors);
        }

        if (isNew)
        {
            store.Add(state);
        }

        return DangerTypeForTeam.From(found.Value);
    }
}
