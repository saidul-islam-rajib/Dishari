using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public sealed record PartKept(int Number);

public sealed record KeepPart(Guid Id, int Number, string? Fingerprint, Stream Content) : ICommand<PartKept>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class KeepPartHandler(
    IUploadStore uploads, UploadReader reader, SenderCheck senders, IFileStore files, ICurrentUser user)
    : IRequestHandler<KeepPart, PartKept>
{
    public async Task<Result<PartKept>> HandleAsync(KeepPart request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await reader.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<PartKept>(found.Errors);
        }

        var upload = found.Value;
        var check = await senders.CheckAsync(user.AccountId!.Value, cancellationToken);

        if (check.Succeeded)
        {
            check = upload.CheckPart(request.Number, request.Content.Length);
        }

        if (!check.Succeeded)
        {
            return Result.Failure<PartKept>(check.Errors);
        }

        var fingerprint = await Fingerprint.OfAsync(request.Content, cancellationToken);

        if (fingerprint != request.Fingerprint)
        {
            return new Error(UploadErrorCodes.WrongFingerprint, ErrorKind.Invalid);
        }

        request.Content.Position = 0;
        var kept = await files.KeepPartAsync(
            upload.FileKey, upload.StorageName, request.Number, request.Content, request.Content.Length, cancellationToken);
        var part = await uploads.FindPartAsync(upload.Id, request.Number, cancellationToken);

        if (part is null)
        {
            part = new UploadPart(upload.Id, request.Number);
            uploads.Add(part);
        }

        part.Keep(kept.Mark, fingerprint);
        return new PartKept(request.Number);
    }
}
