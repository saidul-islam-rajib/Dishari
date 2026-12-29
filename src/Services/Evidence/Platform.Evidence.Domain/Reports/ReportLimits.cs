using Platform.Domain;

namespace Platform.Evidence.Domain.Reports;

public sealed record ReportLimits(int MostFiles, int LeastAccuracyMetres, int OldestDays, int ClockMinutes)
{
    public Result<Unit> Check(Sighting sighting, int files, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sighting);
        Error[] errors = [.. FindFaults(sighting, files, now)];
        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    public Result<Unit> CheckTime(DateTimeOffset at, DateTimeOffset now, string field) =>
        at > now.AddMinutes(ClockMinutes) || at < now.AddDays(-OldestDays)
            ? new Error(
                ReportErrorCodes.WrongTime, ErrorKind.Invalid, field, new Dictionary<string, object> { ["days"] = OldestDays })
            : Unit.Value;

    private IEnumerable<Error> FindFaults(Sighting sighting, int files, DateTimeOffset now)
    {
        if (sighting.AccuracyMetres is { } accuracy && !(accuracy >= 0 && accuracy <= LeastAccuracyMetres))
        {
            yield return new Error(ReportErrorCodes.PlaceUnsure, ErrorKind.Invalid, "accuracyMetres");
        }

        if (sighting.PhoneMetres is { } metres && !(metres >= 0 && double.IsFinite(metres)))
        {
            yield return new Error(ReportErrorCodes.PlaceUnsure, ErrorKind.Invalid, "phoneMetres");
        }

        foreach (var error in CheckTime(sighting.SeenAt, now, "seenAt").Errors)
        {
            yield return error;
        }

        if (files > MostFiles)
        {
            yield return new Error(
                ReportErrorCodes.TooManyFiles, ErrorKind.Invalid, "files", new Dictionary<string, object> { ["limit"] = MostFiles });
        }
    }
}

public static class ReportErrorCodes
{
    public const string Unknown = "reports.unknown";
    public const string AlreadyThere = "reports.already_there";
    public const string PlaceUnsure = "reports.place_unsure";
    public const string WrongTime = "reports.wrong_time";
    public const string TooMany = "reports.too_many";
    public const string TooManyFiles = "reports.too_many_files";
    public const string FileUsed = "reports.file_used";
}
