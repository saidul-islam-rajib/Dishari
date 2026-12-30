using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Platform.Evidence.Application.Files;

namespace Platform.Evidence.Infrastructure.Files;

internal sealed class S3FileStore(IAmazonS3 storage, StorageOptions options) : IFileStore
{
    public async Task<string> StartAsync(string key, string kind, CancellationToken cancellationToken)
    {
        var request = new InitiateMultipartUploadRequest { BucketName = Incoming, Key = key, ContentType = kind };
        return (await storage.InitiateMultipartUploadAsync(request, cancellationToken)).UploadId;
    }

    public async Task<StoredPart> KeepPartAsync(
        string key, string upload, int number, Stream content, long length, CancellationToken cancellationToken)
    {
        var request = new UploadPartRequest
        {
            BucketName = Incoming,
            Key = key,
            UploadId = upload,
            PartNumber = number,
            InputStream = content,
            PartSize = length,
        };
        return new StoredPart(number, (await storage.UploadPartAsync(request, cancellationToken)).ETag);
    }

    public async Task FinishAsync(
        string key, string upload, IReadOnlyCollection<StoredPart> parts, CancellationToken cancellationToken)
    {
        var request = new CompleteMultipartUploadRequest
        {
            BucketName = Incoming,
            Key = key,
            UploadId = upload,
            PartETags = [.. parts.OrderBy(part => part.Number).Select(part => new PartETag(part.Number, part.Mark))],
        };

        try
        {
            await storage.CompleteMultipartUploadAsync(request, cancellationToken);
        }
        catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound)
        {
            await storage.GetObjectMetadataAsync(Incoming, key, cancellationToken);
        }
    }

    public async Task CancelAsync(string key, string upload, CancellationToken cancellationToken)
    {
        try
        {
            await storage.AbortMultipartUploadAsync(
                new AbortMultipartUploadRequest { BucketName = Incoming, Key = key, UploadId = upload }, cancellationToken);
        }
        catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound)
        {
        }
    }

    public async Task<OpenedFile?> OpenAsync(FilePlace place, string key, FileRange? range, CancellationToken cancellationToken)
    {
        var request = new GetObjectRequest { BucketName = options.Places[place], Key = key };

        if (range is not null)
        {
            request.ByteRange = new ByteRange($"bytes={range.From}-{range.To}");
        }

        try
        {
            var answer = await storage.GetObjectAsync(request, cancellationToken);
            var total = long.TryParse(answer.ContentRange?.Split('/')[^1], out var size) ? size : answer.ContentLength;
            return new OpenedFile(answer.ResponseStream, answer.Headers.ContentType, answer.ContentLength, total);
        }
        catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task KeepAsync(FilePlace place, string key, string kind, Stream content, CancellationToken cancellationToken) =>
        storage.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = options.Places[place],
                Key = key,
                ContentType = kind,
                InputStream = content,
                AutoCloseStream = false,
            },
            cancellationToken);

    public async Task LockAsync(FilePlace from, string key, CancellationToken cancellationToken)
    {
        var request = new CopyObjectRequest
        {
            SourceBucket = options.Places[from],
            SourceKey = key,
            DestinationBucket = options.Places[FilePlace.Locked],
            DestinationKey = key,
        };

        try
        {
            await storage.CopyObjectAsync(request, cancellationToken);
        }
        catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        await DeleteAsync(from, key, cancellationToken);
    }

    public Task DeleteAsync(FilePlace place, string key, CancellationToken cancellationToken) =>
        storage.DeleteObjectAsync(options.Places[place], key, cancellationToken);

    private string Incoming => options.Places[FilePlace.Incoming];
}
