using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Senders;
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
    SenderCheck senders,
    UploadLimits limits,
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

        var owner = user.AccountId!.Value;
        var sender = await senders.CheckAsync(owner, cancellationToken);

        if (!sender.Succeeded)
        {
            return Result.Failure<UploadView>(sender.Errors);
        }

        var allowed = await limits.CheckAsync(owner, plan, cancellationToken);

        if (!allowed.Succeeded)
        {
            return Result.Failure<UploadView>(allowed.Errors);
        }

        var upload = new Upload(id, owner, plan, clock.GetUtcNow());

        if (await uploads.WasSentAsync(upload, cancellationToken))
        {
            return new Error(UploadErrorCodes.SentBefore, ErrorKind.Conflict);
        }

        upload.OpenAt(await files.StartAsync(upload.FileKey, plan.ContentType, cancellationToken));
        uploads.Add(upload);
        return UploadView.Of(upload, []);
    }
}
