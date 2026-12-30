using Platform.Domain;

namespace Platform.Payments.Domain.Transfers;

public readonly record struct TransferId(Guid Value) : IEntityId<TransferId>
{
    public static TransferId From(Guid value) => new(value);
}

public enum TransferKind
{
    Test,
    Payout,
    Refund,
}

public enum TransferState
{
    Ready,
    Sending,
    Sent,
    Refused,
}

public sealed record TransferEnded(TransferId Id, TransferKind Kind, Guid SubjectId, long Paisa, bool IsSent, DateTimeOffset OccurredAt)
    : DomainEvent(Id.Value, OccurredAt);

public sealed class Transfer : AggregateRoot<TransferId>
{
    public Transfer(TransferId id, TransferKind kind, Guid subjectId, long paisa, byte[]? receiver, string? paysBack, DateTimeOffset now)
        : base(id)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);

        if ((receiver is null) == (paysBack is null))
        {
            throw new ArgumentException("Money goes to a receiver or back to where it came from.", nameof(receiver));
        }

        (Kind, SubjectId, Paisa, Receiver, PaysBack) = (kind, subjectId, paisa, receiver, paysBack);
        (MadeAt, NextAt) = (now, now);
    }

    private Transfer()
    {
    }

    public TransferKind Kind { get; private set; }

    public Guid SubjectId { get; private set; }

    public long Paisa { get; private set; }

    public byte[]? Receiver { get; private set; }

    public string? PaysBack { get; private set; }

    public TransferState State { get; private set; }

    public string? CompanyNumber { get; private set; }

    public int Tries { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public DateTimeOffset? NextAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool IsOver => State is TransferState.Sent or TransferState.Refused;

    public void Try(DateTimeOffset nextAt)
    {
        if (!IsOver)
        {
            State = TransferState.Sending;
            Tries++;
            NextAt = nextAt;
        }
    }

    public void End(bool isSent, string? companyNumber, DateTimeOffset now)
    {
        if (IsOver)
        {
            return;
        }

        State = isSent ? TransferState.Sent : TransferState.Refused;
        CompanyNumber = companyNumber;
        Receiver = null;
        NextAt = null;
        EndedAt = now;
        Raise(new TransferEnded(Id, Kind, SubjectId, Paisa, isSent, now));
    }
}
