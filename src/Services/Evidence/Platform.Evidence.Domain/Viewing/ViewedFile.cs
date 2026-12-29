namespace Platform.Evidence.Domain.Viewing;

public sealed class ViewedFile(Guid accountId, Guid uploadId, DateTimeOffset viewedAt)
{
    public Guid AccountId { get; private set; } = accountId;

    public Guid UploadId { get; private set; } = uploadId;

    public DateTimeOffset ViewedAt { get; private set; } = viewedAt;

    public void SeeAgain(DateTimeOffset now) => ViewedAt = now;
}
