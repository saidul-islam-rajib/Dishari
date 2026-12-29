using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.DependencyInjection;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;

namespace Platform.Evidence.Tests.Files;

internal static class CheckedFiles
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task CheckAsync(this EvidenceApp app, SampleFile file, byte[] copy)
    {
        using var content = new MemoryStream(copy);
        await app.Services.GetRequiredService<IAmazonS3>().PutObjectAsync(
            new PutObjectRequest { BucketName = "checked", Key = file.Id.ToString(), InputStream = content, ContentType = "image/jpeg" }, Token);
        await app.UseAsync(async services =>
        {
            var context = services.GetRequiredService<EvidenceContext>();
            var upload = await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token);
            upload!.Accept(new CheckedCopy("image/jpeg", copy.Length, "test"));
            return await context.SaveChangesAsync(Token);
        });
    }
}
