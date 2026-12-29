using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public sealed record UploadView(Guid Id, UploadState State, int PartBytes, int Parts, IReadOnlyList<int> Kept, string? Refusal = null)
{
    public static UploadView Of(Upload upload, IEnumerable<int> kept)
    {
        ArgumentNullException.ThrowIfNull(upload);
        return new(upload.Id.Value, upload.State, upload.Plan.PartBytes, upload.Plan.Parts, [.. kept.Order()], upload.Refusal);
    }
}

public sealed class UploadReader(IUploadStore uploads, ICurrentUser user)
{
    public async Task<Result<Upload>> FindOwnAsync(Guid id, CancellationToken cancellationToken) =>
        await uploads.FindAsync(new UploadId(id), cancellationToken) is { } upload && upload.OwnerId == user.AccountId
            ? upload
            : new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound);

    public async Task<UploadView> ShowAsync(Upload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        return UploadView.Of(upload, (await uploads.ListPartsAsync(upload.Id, cancellationToken)).Select(part => part.Number));
    }
}

public sealed record GetUpload(Guid Id) : IQuery<UploadView>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class GetUploadHandler(UploadReader reader) : IRequestHandler<GetUpload, UploadView>
{
    public async Task<Result<UploadView>> HandleAsync(GetUpload request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await reader.FindOwnAsync(request.Id, cancellationToken);
        return found.Succeeded ? await reader.ShowAsync(found.Value, cancellationToken) : Result.Failure<UploadView>(found.Errors);
    }
}
