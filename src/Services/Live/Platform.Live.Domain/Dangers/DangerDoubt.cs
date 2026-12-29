namespace Platform.Live.Domain.Dangers;

public sealed class DangerDoubt(DangerId dangerId, Guid doubtId)
{
    public DangerId DangerId { get; private set; } = dangerId;

    public Guid DoubtId { get; private set; } = doubtId;

    public DateTimeOffset WarnedAt { get; private set; }

    public void Learn(DateTimeOffset warnedAt)
    {
        if (warnedAt > WarnedAt)
        {
            WarnedAt = warnedAt;
        }
    }
}
