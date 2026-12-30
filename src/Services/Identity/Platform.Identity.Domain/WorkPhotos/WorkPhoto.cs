using Platform.Domain;
using Platform.Identity.Domain.Papers;

namespace Platform.Identity.Domain.WorkPhotos;

public readonly record struct WorkPhotoId(Guid Value) : IEntityId<WorkPhotoId>
{
    public static WorkPhotoId From(Guid value) => new(value);
}

public static class WorkPhotoErrorCodes
{
    public const string NotNeeded = "work_photos.not_needed";
    public const string TooEarly = "work_photos.too_early";
    public const string BeingChecked = "work_photos.being_checked";
    public const string AgreementNeeded = "work_photos.agreement_needed";
    public const string Decided = "work_photos.decided";
    public const string UnknownRefusal = "work_photos.unknown_refusal";
}

public enum WorkPhotoState
{
    None,
    Waiting,
    Refused,
    Accepted,
}

public sealed class WorkPhoto : AggregateRoot<WorkPhotoId>
{
    public WorkPhoto(WorkPhotoId id, DateOnly goodUntil)
        : base(id) => GoodUntil = goodUntil;

    private WorkPhoto()
    {
    }

    public Guid AccountId => Id.Value;

    public WorkPhotoState State { get; private set; }

    public DateOnly GoodUntil { get; private set; }

    public PaperPictureId? PictureId { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset? AgreedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public string? Refusal { get; private set; }

    public string? RefusalNote { get; private set; }

    public int RefusedInARow { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public string? OffReason { get; private set; }

    public bool IsOff => OffReason is not null;

    public DateOnly CanSendFrom(int earlyDays) => State == WorkPhotoState.Refused ? DateOnly.MinValue : GoodUntil.AddDays(-earlyDays);

    public Result Send(PaperPictureId picture, string? note, bool agrees, bool isTime, DateTimeOffset now)
    {
        var problem = this switch
        {
            { IsOff: true } => new Error(WorkPhotoErrorCodes.NotNeeded, ErrorKind.Conflict),
            { State: WorkPhotoState.Waiting } => new Error(WorkPhotoErrorCodes.BeingChecked, ErrorKind.Conflict),
            _ when !isTime => new Error(WorkPhotoErrorCodes.TooEarly, ErrorKind.Conflict),
            { AgreedAt: null } when !agrees => new Error(WorkPhotoErrorCodes.AgreementNeeded, ErrorKind.Invalid, "agrees"),
            _ => null,
        };

        if (problem is not null)
        {
            return problem;
        }

        State = WorkPhotoState.Waiting;
        PictureId = picture;
        Note = note;
        AgreedAt ??= now;
        SentAt = now;
        return Result.Success();
    }

    public void Accept(DateOnly goodUntil, Guid by, DateTimeOffset now)
    {
        Decide(WorkPhotoState.Accepted, by, now);
        GoodUntil = goodUntil;
        RefusedInARow = 0;
    }

    public void Refuse(string refusal, string? note, DateOnly goodUntil, Guid by, DateTimeOffset now)
    {
        Decide(WorkPhotoState.Refused, by, now);
        Refusal = refusal;
        RefusalNote = note;
        RefusedInARow++;
        GoodUntil = goodUntil < GoodUntil ? goodUntil : GoodUntil;
    }

    public void SwitchOff(string reason)
    {
        OffReason = reason;
        Clear();
        State = WorkPhotoState.None;
    }

    public void SwitchOn(DateOnly goodUntil)
    {
        OffReason = null;
        GoodUntil = goodUntil;
    }

    private void Decide(WorkPhotoState state, Guid by, DateTimeOffset now)
    {
        Clear();
        State = state;
        DecidedBy = by;
        DecidedAt = now;
    }

    private void Clear()
    {
        PictureId = null;
        Note = null;
        Refusal = null;
        RefusalNote = null;
    }
}
