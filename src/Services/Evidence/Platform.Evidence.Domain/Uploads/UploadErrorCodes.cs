namespace Platform.Evidence.Domain.Uploads;

public static class UploadErrorCodes
{
    public const string Unknown = "uploads.unknown";
    public const string AlreadyThere = "uploads.already_there";
    public const string UnknownKind = "uploads.unknown_kind";
    public const string Closed = "uploads.closed";
    public const string UnknownPart = "uploads.unknown_part";
    public const string WrongSize = "uploads.wrong_size";
    public const string WrongFingerprint = "uploads.wrong_fingerprint";
    public const string PartsMissing = "uploads.parts_missing";
    public const string TooLarge = "uploads.too_large";
    public const string TooMany = "uploads.too_many";
    public const string SentBefore = "uploads.sent_before";
    public const string NumberNeeded = "uploads.number_needed";
    public const string AgeNeeded = "uploads.age_needed";
    public const string GuardianNeeded = "uploads.guardian_needed";
    public const string Unreadable = "uploads.unreadable";
    public const string WrongDimensions = "uploads.wrong_dimensions";
    public const string Locked = "uploads.locked";
    public const string Hidden = "uploads.hidden";
    public const string NotChecked = "uploads.not_checked";
    public const string ViewingStopped = "uploads.viewing_stopped";
    public const string NotStopped = "uploads.not_stopped";
    public const string WrongRange = "uploads.wrong_range";
    public const string Paused = "uploads.paused";
}
