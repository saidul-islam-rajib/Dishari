using Platform.Domain;

namespace Platform.Evidence.Domain.Uploads;

public readonly record struct UploadId(Guid Value) : IEntityId<UploadId>
{
    public static UploadId From(Guid value) => new(value);
}

public enum FileKind
{
    Picture,
    Video,
}

public enum UploadState
{
    Open,
    Received,
    Checked,
    Locked,
    Leaving,
    Deleted,
}

public sealed record UploadPlan(FileKind Kind, string ContentType, long Bytes, int PartBytes, string Fingerprint)
{
    public const int SmallestPartBytes = 5 * 1024 * 1024;
    public const int MostParts = 10_000;

    public int Parts => (int)Math.Min(int.MaxValue, ((Bytes - 1) / PartBytes) + 1);

    public int BytesOf(int number) => number < Parts ? PartBytes : (int)(Bytes - ((long)PartBytes * (Parts - 1)));
}

public sealed record UploadReceived(Guid EventId, DateTimeOffset OccurredAt, UploadId UploadId, UploadPlan Plan)
    : DomainEvent(EventId, OccurredAt);

public sealed record CheckedCopy(string ContentType, long Bytes, string CheckedBy);

public sealed class Upload : AggregateRoot<UploadId>
{
    public Upload(UploadId id, Guid ownerId, UploadPlan plan, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(plan);
        OwnerId = ownerId;
        Plan = plan;
        KeptBytes = plan.Bytes;
        StartedAt = now;
    }

    private Upload()
    {
    }

    public Guid? OwnerId { get; private set; }

    public UploadPlan Plan { get; private set; } = null!;

    public Guid? VideoId { get; private set; }

    public string StorageName { get; private set; } = string.Empty;

    public UploadState State { get; private set; }

    public long KeptBytes { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? ReceivedAt { get; private set; }

    public DateTimeOffset? KeptSince { get; private set; }

    public string? CheckedType { get; private set; }

    public long CheckedBytes { get; private set; }

    public string? CheckedBy { get; private set; }

    public string? Refusal { get; private set; }

    public double? LockScore { get; private set; }

    public DateTimeOffset? LockedAt { get; private set; }

    public DateTimeOffset? PutAwayAt { get; private set; }

    public DateTimeOffset? HiddenAt { get; private set; }

    public Guid? ProvesHoleId { get; private set; }

    public bool Teaches { get; private set; }

    public DateTimeOffset? FirstCopyGoneAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public string FileKey => Id.Value.ToString();

    public static Upload CutFrom(Guid videoId, UploadId id, Guid ownerId, CheckedCopy copy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(copy);
        var plan = new UploadPlan(FileKind.Picture, copy.ContentType, copy.Bytes, UploadPlan.SmallestPartBytes, string.Empty);
        return new Upload(id, ownerId, plan, now)
        {
            VideoId = videoId,
            ReceivedAt = now,
            KeptSince = now,
            FirstCopyGoneAt = now,
            CheckedType = copy.ContentType,
            CheckedBytes = copy.Bytes,
            CheckedBy = copy.CheckedBy,
            State = UploadState.Checked,
        };
    }

    public void OpenAt(string storageName) => StorageName = storageName;

    public Result<Unit> CheckPart(int number, long bytes) => (State, number) switch
    {
        (not UploadState.Open, _) => new Error(UploadErrorCodes.Closed, ErrorKind.Conflict),
        _ when number < 1 || number > Plan.Parts => new Error(UploadErrorCodes.UnknownPart, ErrorKind.Invalid),
        _ when bytes != Plan.BytesOf(number) => new Error(UploadErrorCodes.WrongSize, ErrorKind.Invalid),
        _ => Unit.Value,
    };

    public Result<Unit> Receive(IReadOnlyCollection<UploadPart> parts, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var numbers = parts.Select(part => part.Number).ToHashSet();
        var missing = Enumerable.Range(1, Plan.Parts).Where(number => !numbers.Contains(number)).ToArray();

        if (missing.Length > 0)
        {
            return new Error(
                UploadErrorCodes.PartsMissing,
                ErrorKind.Conflict,
                details: new Dictionary<string, object> { ["parts"] = missing.Length, ["first"] = missing[0] });
        }

        if (Fingerprint.OfParts(parts.OrderBy(part => part.Number).Select(part => part.Fingerprint)) != Plan.Fingerprint)
        {
            return new Error(UploadErrorCodes.WrongFingerprint, ErrorKind.Invalid);
        }

        State = UploadState.Received;
        ReceivedAt = now;
        KeptSince = now;
        Raise(new UploadReceived(eventId, now, Id, Plan));
        return Unit.Value;
    }

    public void Accept(CheckedCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);

        if (State is UploadState.Checked or UploadState.Locked)
        {
            return;
        }

        CheckedBytes = copy.Bytes;
        KeptBytes += copy.Bytes;

        if (State == UploadState.Received)
        {
            CheckedType = copy.ContentType;
            CheckedBy = copy.CheckedBy;
            State = UploadState.Checked;
        }
        else
        {
            State = UploadState.Leaving;
        }
    }

    public void Refuse(string reason, string checkedBy)
    {
        if (State == UploadState.Received)
        {
            Refusal = reason;
            CheckedBy = checkedBy;
            State = UploadState.Leaving;
        }
    }

    public void Lock(double score, string checkedBy, DateTimeOffset now)
    {
        if (State is UploadState.Received or UploadState.Leaving)
        {
            State = UploadState.Locked;
            Refusal = UploadErrorCodes.Locked;
            CheckedBy = checkedBy;
            LockScore = score;
            LockedAt = now;
        }
    }

    public void PutAway(DateTimeOffset now) => PutAwayAt = now;

    public void Hide(DateTimeOffset now) => HiddenAt ??= now;

    public void ShowAgain() => HiddenAt = null;

    public Result<Unit> CheckView() => this switch
    {
        { HiddenAt: not null } => new Error(UploadErrorCodes.Hidden, ErrorKind.NotFound),
        { State: UploadState.Received } => new Error(UploadErrorCodes.NotChecked, ErrorKind.Conflict),
        { State: UploadState.Checked } => Unit.Value,
        _ => new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound),
    };

    public void Prove(Guid holeId) => ProvesHoleId = holeId;

    public void LetGo(DateTimeOffset now)
    {
        if (ProvesHoleId is not null)
        {
            ProvesHoleId = null;
            KeptSince = now;
        }
    }

    public void KeepForTraining() => Teaches = true;

    public Result<Unit> AskToDelete()
    {
        if (State == UploadState.Locked)
        {
            return new Error(UploadErrorCodes.Locked, ErrorKind.Conflict);
        }

        if (State != UploadState.Deleted)
        {
            State = UploadState.Leaving;
        }

        return Unit.Value;
    }

    public void ForgetOwner()
    {
        if (AskToDelete().Succeeded)
        {
            OwnerId = null;
        }
    }

    public void LoseFirstCopy(DateTimeOffset now)
    {
        FirstCopyGoneAt = now;
        KeptBytes = CheckedBytes;
    }

    public void Delete(DateTimeOffset now)
    {
        FirstCopyGoneAt ??= now;
        KeptBytes = 0;
        CheckedBytes = 0;
        DeletedAt = now;
        State = UploadState.Deleted;
    }
}

public sealed class UploadPart
{
    public UploadPart(UploadId uploadId, int number)
    {
        UploadId = uploadId;
        Number = number;
    }

    private UploadPart()
    {
    }

    public UploadId UploadId { get; private set; }

    public int Number { get; private set; }

    public string Mark { get; private set; } = string.Empty;

    public string Fingerprint { get; private set; } = string.Empty;

    public void Keep(string mark, string fingerprint)
    {
        Mark = mark;
        Fingerprint = fingerprint;
    }
}
