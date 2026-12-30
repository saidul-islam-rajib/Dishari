using Platform.Domain;

namespace Platform.Accounts.Domain.Accounts;

public readonly record struct AccountId(Guid Value) : IEntityId<AccountId>
{
    public static AccountId From(Guid value) => new(value);
}

public sealed class Account : AggregateRoot<AccountId>
{
    private Account(AccountId id, PersonName name, DateTimeOffset now)
        : base(id)
    {
        Name = name.Value;
        CreatedAt = now;
    }

    private Account()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public byte[]? NumberContent { get; private set; }

    public byte[]? NumberIndex { get; private set; }

    public byte[]? EmailContent { get; private set; }

    public byte[]? EmailIndex { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool ShowsNumber { get; private set; }

    public static Account Open(AccountId id, PersonName name, ProtectedContact number, DateTimeOffset now) =>
        Open(id, name, ContactKind.Number, number, now);

    public static Account Open(
        AccountId id,
        PersonName name,
        ContactKind kind,
        ProtectedContact contact,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(contact);
        var account = new Account(id, name, now);
        account.Set(kind, contact);
        return account;
    }

    public bool IsNamed(string? name) =>
        PersonName.Create(name) is { Succeeded: true, Value.Value: var given }
        && string.Equals(given, Name, StringComparison.OrdinalIgnoreCase);

    public void MoveTo(ProtectedContact number)
    {
        ArgumentNullException.ThrowIfNull(number);
        Set(ContactKind.Number, number);
    }

    public bool IsReachedBy(ContactKind kind, byte[] index) =>
        (kind == ContactKind.Email ? EmailIndex : NumberIndex) is { } own && own.AsSpan().SequenceEqual(index);

    public void ShowNumber(bool isShown) => ShowsNumber = isShown;

    public void Lose(ContactKind kind) => Set(kind, contact: null);

    private void Set(ContactKind kind, ProtectedContact? contact)
    {
        if (kind == ContactKind.Email)
        {
            EmailContent = contact?.Content;
            EmailIndex = contact?.Index;
        }
        else
        {
            NumberContent = contact?.Content;
            NumberIndex = contact?.Index;
            ShowsNumber = ShowsNumber && contact is not null;
        }
    }
}
