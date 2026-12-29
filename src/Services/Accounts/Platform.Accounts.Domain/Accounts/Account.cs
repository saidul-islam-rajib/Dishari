using Platform.Domain;

namespace Platform.Accounts.Domain.Accounts;

public readonly record struct AccountId(Guid Value) : IEntityId<AccountId>
{
    public static AccountId From(Guid value) => new(value);
}

public sealed class Account : AggregateRoot<AccountId>
{
    private Account(AccountId id, PersonName name, ProtectedContact number, DateTimeOffset now)
        : base(id)
    {
        Name = name.Value;
        NumberContent = number.Content;
        NumberIndex = number.Index;
        CreatedAt = now;
    }

    private Account()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public byte[]? NumberContent { get; private set; }

    public byte[]? NumberIndex { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Account Open(AccountId id, PersonName name, ProtectedContact number, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(number);
        return new Account(id, name, number, now);
    }

    public bool IsNamed(string? name) =>
        PersonName.Create(name) is { Succeeded: true, Value.Value: var given }
        && string.Equals(given, Name, StringComparison.OrdinalIgnoreCase);

    public void MoveTo(ProtectedContact number)
    {
        ArgumentNullException.ThrowIfNull(number);
        NumberContent = number.Content;
        NumberIndex = number.Index;
    }

    public void LoseNumber()
    {
        NumberContent = null;
        NumberIndex = null;
    }
}
