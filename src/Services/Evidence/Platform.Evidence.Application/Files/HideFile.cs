using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Files;

public sealed record HideFile(Guid Id, bool Hidden, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);

    public AuditSubject Audit => new(Hidden ? "uploads.hide" : "uploads.show", Id.ToString(), Reason);
}

public sealed class HideFileHandler(IUploadStore uploads, TimeProvider clock) : IRequestHandler<HideFile, Unit>
{
    public async Task<Result<Unit>> HandleAsync(HideFile request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await uploads.FindAsync(new UploadId(request.Id), cancellationToken) is not { } upload)
        {
            return new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound);
        }

        if (request.Hidden)
        {
            upload.Hide(clock.GetUtcNow());
        }
        else
        {
            upload.ShowAgain();
        }

        return Unit.Value;
    }
}
