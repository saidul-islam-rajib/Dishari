using Platform.Domain;

namespace Platform.Identity.Domain.Papers;

public readonly record struct PaperPictureId(Guid Value) : IEntityId<PaperPictureId>
{
    public static PaperPictureId From(Guid value) => new(value);
}

public sealed class PaperPicture : AggregateRoot<PaperPictureId>
{
    public PaperPicture(PaperPictureId id, Guid accountId, string format, byte[] content, DateTimeOffset now)
        : base(id)
    {
        AccountId = accountId;
        Format = format;
        Content = content;
        KeptAt = now;
    }

    private PaperPicture()
    {
    }

    public Guid AccountId { get; private set; }

    public string Format { get; private set; } = string.Empty;

    public byte[] Content { get; private set; } = [];

    public DateTimeOffset KeptAt { get; private set; }

    public PaperId? PaperId { get; private set; }

    public bool IsForWork { get; private set; }

    public bool IsFree => PaperId is null && !IsForWork;

    public void Join(PaperId paper) => PaperId = paper;

    public void UseForWork() => IsForWork = true;
}
