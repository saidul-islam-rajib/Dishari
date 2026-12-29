namespace Platform.Accounts.Domain.Accounts;

public sealed class BlockedNumber(byte[] numberIndex, AccountId accountId)
{
    public byte[] NumberIndex { get; private set; } = numberIndex;

    public AccountId AccountId { get; private set; } = accountId;

    public void GoTo(AccountId accountId) => AccountId = accountId;
}
