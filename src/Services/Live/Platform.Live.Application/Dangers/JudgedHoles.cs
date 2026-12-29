using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Contracts.Events;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public interface IJudgedHoleStore
{
    Task<bool> LearnAsync(DangerId id, int number, CancellationToken cancellationToken);
}

public sealed record HoleVerdict(
    Guid HoleId, int Number, bool Approved, DangerDetails Details, DateTimeOffset SeenAt, Guid? By, DateTimeOffset At, string? Reason);

public sealed class JudgedHoles(IJudgedHoleStore judged, IDangerStore dangers, DangerWork work, IIdentifierSource identifiers)
{
    public async Task<Result<Unit>> KeepAsync(HoleVerdict verdict, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verdict);
        var id = new DangerId(verdict.HoleId);

        if (!await judged.LearnAsync(id, verdict.Number, cancellationToken))
        {
            return Unit.Value;
        }

        var stamp = new DangerStamp(identifiers.Next(), verdict.At, verdict.By, verdict.Reason);
        var known = await dangers.FindAsync(id, cancellationToken);

        if (!verdict.Approved)
        {
            known?.Withdraw(stamp);
            return Unit.Value;
        }

        var type = await work.CheckAsync(verdict.Details, cancellationToken);

        if (!type.Succeeded)
        {
            return Result.Failure<Unit>(type.Errors);
        }

        if (known is null)
        {
            dangers.Add(Danger.Approve(id, verdict.Details, type.Value.State, verdict.SeenAt, stamp));
        }
        else
        {
            known.ApproveAgain(verdict.Details, type.Value.State, verdict.SeenAt, stamp);
        }

        return Unit.Value;
    }
}

public sealed class TellHoleState(IEventPublisher publisher) : IDomainEventHandler<DangerChanged>
{
    public Task HandleAsync(DangerChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var id = domainEvent.DangerId.Value;
        var facts = domainEvent.Facts;
        return publisher.PublishAsync(
            new HoleStateChanged(id, domainEvent.Version, facts.State == DangerState.Active, facts.MergedInto), id.ToString());
    }
}
