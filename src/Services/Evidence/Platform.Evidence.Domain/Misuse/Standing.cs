using Platform.Domain;

namespace Platform.Evidence.Domain.Misuse;

public sealed class Standing(IEnumerable<MisuseStep> steps, DateTimeOffset now)
{
    private readonly MisuseStep[] _inForce = [.. steps.Where(step => step.IsInForce(now))];

    public bool HasUploadLimit => _inForce.Any(step => step.Kind == StepKind.UploadLimit);

    public bool IsBlocked => _inForce.Any(step => step.Kind == StepKind.Block);

    public Result<Unit> CheckReports() => Check(step => step.Scope == StepScope.Everything);

    public Result<Unit> CheckUploads() => Check(_ => true);

    private Result<Unit> Check(Func<MisuseStep, bool> applies)
    {
        if (IsBlocked)
        {
            return new Error(MisuseErrorCodes.Blocked, ErrorKind.Forbidden);
        }

        var last = _inForce
            .Where(step => step.Kind == StepKind.Suspension && applies(step))
            .MaxBy(step => step.EndsAt);
        return last?.EndsAt is { } end
            ? new Error(
                MisuseErrorCodes.Suspended,
                ErrorKind.Limited,
                details: new Dictionary<string, object> { ["hours"] = (int)Math.Ceiling((end - now).TotalHours) })
            : Unit.Value;
    }
}
