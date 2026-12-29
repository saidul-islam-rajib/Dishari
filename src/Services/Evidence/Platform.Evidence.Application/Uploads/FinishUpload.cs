using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public sealed record FinishUpload(Guid Id) : ICommand<UploadView>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class FinishUploadHandler(
    IUploadStore uploads,
    UploadReader reader,
    SenderCheck senders,
    IFileStore files,
    HoleProof proof,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<FinishUpload, UploadView>
{
    public async Task<Result<UploadView>> HandleAsync(FinishUpload request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await reader.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<UploadView>(found.Errors);
        }

        var upload = found.Value;
        var parts = await uploads.ListPartsAsync(upload.Id, cancellationToken);

        if (upload.State == UploadState.Open)
        {
            var sender = await senders.CheckAsync(user.AccountId!.Value, cancellationToken);

            if (!sender.Succeeded)
            {
                return Result.Failure<UploadView>(sender.Errors);
            }

            await uploads.WaitForTurnAsync(upload.Plan.Fingerprint, cancellationToken);

            if (await uploads.WasSentAsync(upload, cancellationToken))
            {
                return new Error(UploadErrorCodes.SentBefore, ErrorKind.Conflict);
            }

            var received = upload.Receive(parts, identifiers.Next(), clock.GetUtcNow());

            if (!received.Succeeded)
            {
                return Result.Failure<UploadView>(received.Errors);
            }

            await proof.ProtectAsync(upload, cancellationToken);
            await files.FinishAsync(
                upload.FileKey,
                upload.StorageName,
                [.. parts.Select(part => new StoredPart(part.Number, part.Mark))],
                cancellationToken);
        }

        return UploadView.Of(upload, parts.Select(part => part.Number));
    }
}
