using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed class DangerWork(
    IDangerStore dangers,
    DangerTypeReader types,
    DangerRules rules,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public DangerStamp Stamp(string? reason) =>
        new(identifiers.Next(), clock.GetUtcNow(), user.AccountId!.Value, reason?.Trim());

    public async Task<Result<Danger>> FindAsync(Guid id, int version, CancellationToken cancellationToken) =>
        id == Guid.Empty ? Unknown() : await dangers.FindAsync(new DangerId(id), cancellationToken) switch
        {
            null => Unknown(),
            var danger when danger.Version != version => new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict),
            var danger => danger,
        };

    public async Task<Result<KnownDangerType>> CheckAsync(DangerDetails details, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(details);
        var type = await types.FindAsync(details.Type, cancellationToken);

        if (!type.Succeeded)
        {
            return type;
        }

        var accepted = rules.Check(details, type.Value.Definition);
        return accepted.Succeeded ? type : Result.Failure<KnownDangerType>(accepted.Errors);
    }

    public Task<Result<KnownDangerType>> TypeOfAsync(Danger danger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(danger);
        return types.FindAsync(danger.Type, cancellationToken);
    }

    public async Task<Result<KnownDangerType>> CheckChangeAsync(
        Danger danger,
        DangerDetails details,
        CancellationToken cancellationToken)
    {
        var before = await TypeOfAsync(danger, cancellationToken);
        var allowed = before.Succeeded ? DangerRules.CheckTypeChange(before.Value.Definition, details) : Unit.Value;
        return allowed.Succeeded
            ? await CheckAsync(details, cancellationToken)
            : Result.Failure<KnownDangerType>(allowed.Errors);
    }

    private static Error Unknown() => new(DangerErrorCodes.Unknown, ErrorKind.NotFound, "id");
}

public sealed class KeepDangerChange(IDangerStore dangers) : IDomainEventHandler<DangerChanged>
{
    public Task HandleAsync(DangerChanged domainEvent, CancellationToken cancellationToken)
    {
        dangers.Add(DangerChange.From(domainEvent));
        return Task.CompletedTask;
    }
}
