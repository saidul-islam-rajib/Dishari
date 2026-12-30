namespace Platform.Evidence.Domain.Training;

public sealed class GuidePicture
{
    public GuidePicture(string kind, TrainingPictureId pictureId, DateTimeOffset now)
    {
        Kind = kind;
        PictureId = pictureId;
        AddedAt = now;
    }

    private GuidePicture()
    {
    }

    public string Kind { get; private set; } = string.Empty;

    public TrainingPictureId PictureId { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }
}
