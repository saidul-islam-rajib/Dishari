using Platform.Accounts.Domain.Accounts;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Accounts;

public interface IPhoneNumberReader
{
    Result<PhoneNumber> Read(string? text, IReadOnlyList<string> countries);
}

public interface IAccountStore
{
    Task<Account?> FindAsync(AccountId id, CancellationToken cancellationToken);

    Task<Account?> FindLockedAsync(AccountId id, CancellationToken cancellationToken);

    Task<Account?> FindByNumberAsync(byte[] index, CancellationToken cancellationToken);

    Task<Account?> FindByContactAsync(ContactKind kind, byte[] index, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<AccountId, string>> ReadNamesAsync(
        IReadOnlyList<AccountId> ids,
        CancellationToken cancellationToken);

    void Add(Account account);

    void Remove(Account account);
}

internal static class ContactProtection
{
    public static ProtectedContact Protect(this IPersonalData data, PhoneNumber number) =>
        data.ProtectContact(number.Value);

    public static ProtectedContact Protect(this IPersonalData data, EmailAddress email) =>
        data.ProtectContact(email.Value);

    private static ProtectedContact ProtectContact(this IPersonalData data, string value) =>
        new(data.Protect(value), data.Index(value));
}
