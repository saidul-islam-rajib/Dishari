using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public sealed record OwnUpload(
    Guid Id,
    FileKind Kind,
    string ContentType,
    long Bytes,
    UploadState State,
    DateTimeOffset StartedAt,
    DateTimeOffset? ReceivedAt,
    DateTimeOffset? DeletedAt,
    string? Refusal,
    bool Hidden);

public sealed record ListOwnUploads(Guid? After, int? Size) : IQuery<Page<OwnUpload>>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class ListOwnUploadsValidator : AbstractValidator<ListOwnUploads>
{
    public ListOwnUploadsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListOwnUploadsHandler(IUploadStore uploads, ICurrentUser user)
    : IRequestHandler<ListOwnUploads, Page<OwnUpload>>
{
    public async Task<Result<Page<OwnUpload>>> HandleAsync(ListOwnUploads request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var own = await uploads.ListOfAsync(user.AccountId!.Value, request.After, size + 1, cancellationToken);
        return own.Select(upload => new OwnUpload(
            upload.Id.Value,
            upload.Plan.Kind,
            upload.Plan.ContentType,
            upload.Plan.Bytes,
            upload.State,
            upload.StartedAt,
            upload.ReceivedAt,
            upload.DeletedAt,
            upload.Refusal,
            upload.HiddenAt is not null)).ToPage(size);
    }
}

public sealed record DeleteUpload(Guid Id) : ICommand<Unit>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class DeleteUploadHandler(UploadReader reader) : IRequestHandler<DeleteUpload, Unit>
{
    public async Task<Result<Unit>> HandleAsync(DeleteUpload request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await reader.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        return found.Value.AskToDelete();
    }
}
