namespace Platform.Accounts.Domain.Settings;

public sealed record ChangeStamp(Guid Id, DateTimeOffset At, Guid? By, string? Reason = null)
{
    public const int MaximumReasonLength = 500;
}
