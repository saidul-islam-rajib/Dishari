namespace Platform.Accounts.Domain.Settings;

public sealed record ChangeStamp(Guid Id, DateTimeOffset At, Guid? By, string? Reason = null, int? Undoes = null)
{
    public const int MaximumReasonLength = 500;
}
