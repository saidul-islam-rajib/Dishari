namespace Platform.Accounts.Domain.Accounts;

public sealed class BlockedContact(byte[] contactIndex, AccountId accountId)
{
    public byte[] ContactIndex { get; private set; } = contactIndex;

    public AccountId AccountId { get; private set; } = accountId;

    public void GoTo(AccountId accountId) => AccountId = accountId;
}
