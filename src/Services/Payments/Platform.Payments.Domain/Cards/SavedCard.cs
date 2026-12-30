using Platform.Domain;

namespace Platform.Payments.Domain.Cards;

public readonly record struct SavedCardId(Guid Value) : IEntityId<SavedCardId>
{
    public static SavedCardId From(Guid value) => new(value);
}

public static class CardErrorCodes
{
    public const string Unknown = "cards.unknown";
    public const string CanNotBeSaved = "cards.can_not_be_saved";
}

public sealed class SavedCard : AggregateRoot<SavedCardId>
{
    public SavedCard(SavedCardId id, Guid accountId, string way, byte[] codeContent, byte[] codeIndex, string lastDigits, DateTimeOffset now)
        : base(id) =>
        (AccountId, Way, CodeContent, CodeIndex, LastDigits, SavedAt) = (accountId, way, codeContent, codeIndex, lastDigits, now);

    private SavedCard()
    {
    }

    public Guid AccountId { get; private set; }

    public string Way { get; private set; } = string.Empty;

    public byte[] CodeContent { get; private set; } = [];

    public byte[] CodeIndex { get; private set; } = [];

    public string LastDigits { get; private set; } = string.Empty;

    public DateTimeOffset SavedAt { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public int Asked { get; private set; }

    public DateTimeOffset? NextAt { get; private set; }

    public void Remove(DateTimeOffset now)
    {
        if (RemovedAt is null)
        {
            (RemovedAt, NextAt) = (now, now);
        }
    }

    public void Wait(DateTimeOffset nextAt)
    {
        NextAt = nextAt;
        Asked++;
    }
}
