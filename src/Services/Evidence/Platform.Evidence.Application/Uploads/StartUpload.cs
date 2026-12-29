using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public sealed record StartUpload(Guid Id, string? ContentType, long Bytes, int PartBytes, string? Fingerprint) : ICommand<UploadView>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class StartUploadValidator : AbstractValidator<StartUpload>
{
    public const int LargestPartBytes = 8 * 1024 * 1024;

    public StartUploadValidator(IUploadKinds kinds)
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.ContentType).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Must(kind => kinds.Find(kind) is not null).WithErrorCode(UploadErrorCodes.UnknownKind);
        RuleFor(request => request.Bytes).GreaterThan(0).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.PartBytes)
            .InclusiveBetween(UploadPlan.SmallestPartBytes, LargestPartBytes).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Bytes)
            .Must((request, bytes) => bytes <= (long)request.PartBytes * UploadPlan.MostParts)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Fingerprint).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Must(Fingerprint.IsValid).WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class StartUploadHandler(
    IUploadStore uploads,
    UploadReader reader,
    IUploadKinds kinds,
    IFileStore files,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<StartUpload, UploadView>
{
    public async Task<Result<UploadView>> HandleAsync(StartUpload request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new UploadId(request.Id);
        var plan = new UploadPlan(
            kinds.Find(request.ContentType)!.Value, request.ContentType!, request.Bytes, request.PartBytes, request.Fingerprint!);

        if (await uploads.FindAsync(id, cancellationToken) is { } known)
        {
            return known.OwnerId == user.AccountId && known.Plan == plan
                ? await reader.ShowAsync(known, cancellationToken)
                : new Error(UploadErrorCodes.AlreadyThere, ErrorKind.Conflict);
        }

        var name = await files.StartAsync(id.Value.ToString(), plan.ContentType, cancellationToken);
        var upload = new Upload(id, user.AccountId!.Value, plan, name, clock.GetUtcNow());
        uploads.Add(upload);
        return UploadView.Of(upload, []);
    }
}
