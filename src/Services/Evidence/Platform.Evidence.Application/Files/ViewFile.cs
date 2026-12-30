using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Files;

public sealed record WantedRange(long? From, long? To);

public sealed record FileView(OpenedFile File, FileRange? Range);

public sealed record ViewOwnFile(Guid Id, WantedRange? Range) : IQuery<FileView>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed record ViewFile(Guid Id, WantedRange? Range) : IQuery<FileView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class FileViewer(IFileStore files, ISettings settings)
{
    private const long Megabyte = 1024 * 1024;

    public async Task<Result<FileView>> OpenAsync(Upload upload, WantedRange? wanted, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        var allowed = upload.CheckView();

        if (!allowed.Succeeded)
        {
            return Result.Failure<FileView>(allowed.Errors);
        }

        var piece = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.PieceMegabytes) * Megabyte;
        var range = wanted is null ? null : Cut(wanted, upload.CheckedBytes, piece);

        if (wanted is not null && range is null)
        {
            return new Error(
                UploadErrorCodes.WrongRange,
                ErrorKind.Invalid,
                details: new Dictionary<string, object> { ["bytes"] = upload.CheckedBytes });
        }

        return await files.OpenAsync(FilePlace.Checked, upload.FileKey, range, cancellationToken) is { } file
            ? new FileView(file, range)
            : new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound);
    }

    private static FileRange? Cut(WantedRange wanted, long total, long piece)
    {
        var from = wanted.From ?? Math.Max(0, total - (wanted.To ?? 0));
        var last = wanted.From is null ? total - 1 : Math.Min(wanted.To ?? long.MaxValue, total - 1);
        return from < 0 || from > last ? null : new FileRange(from, Math.Min(last, from + piece - 1));
    }
}

public sealed class ViewOwnFileHandler(UploadReader reader, FileViewer viewer) : IRequestHandler<ViewOwnFile, FileView>
{
    public async Task<Result<FileView>> HandleAsync(ViewOwnFile request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await reader.FindOwnAsync(request.Id, cancellationToken);
        return found.Succeeded
            ? await viewer.OpenAsync(found.Value, request.Range, cancellationToken)
            : Result.Failure<FileView>(found.Errors);
    }
}

public sealed class ViewFileHandler(WatchedViewer viewer) : IRequestHandler<ViewFile, FileView>
{
    public Task<Result<FileView>> HandleAsync(ViewFile request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return viewer.OpenAsync(request.Id, request.Range, cancellationToken);
    }
}

public sealed class WatchedViewer(IUploadStore uploads, FileViewer viewer, ViewWatch watch, ICurrentUser user)
{
    public async Task<Result<FileView>> OpenAsync(Guid id, WantedRange? range, CancellationToken cancellationToken)
    {
        if (await uploads.FindAsync(new UploadId(id), cancellationToken) is not { } upload)
        {
            return new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound);
        }

        var allowed = upload.CheckView();

        if (allowed.Succeeded)
        {
            allowed = await watch.CheckAsync(user.AccountId!.Value, upload.Id, cancellationToken);
        }

        return allowed.Succeeded
            ? await viewer.OpenAsync(upload, range, cancellationToken)
            : Result.Failure<FileView>(allowed.Errors);
    }
}
