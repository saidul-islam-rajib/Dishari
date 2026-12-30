using Platform.Accounts.Domain.Codes;
using Platform.Domain;

namespace Platform.Accounts.Domain.Messages;

public readonly record struct SentMessageId(Guid Value) : IEntityId<SentMessageId>
{
    public static SentMessageId From(Guid value) => new(value);
}

public enum MessageKind
{
    Code,
    GuardianCode,
    BackupCode,
    RecoveryNotice,
}

public sealed class SentMessage : Entity<SentMessageId>
{
    public SentMessage(SentMessageId id, byte[] contactIndex, MessageKind kind, CodeChannel channel, DateTimeOffset sentAt)
        : base(id)
    {
        ContactIndex = contactIndex;
        Kind = kind;
        Channel = channel;
        SentAt = sentAt;
    }

    private SentMessage()
    {
    }

    public byte[] ContactIndex { get; private set; } = [];

    public MessageKind Kind { get; private set; }

    public CodeChannel Channel { get; private set; }

    public DateTimeOffset SentAt { get; private set; }
}
