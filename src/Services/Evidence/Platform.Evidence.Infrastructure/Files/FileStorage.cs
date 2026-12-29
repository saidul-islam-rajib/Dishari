using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Platform.Evidence.Application.Files;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Evidence.Infrastructure.Files;

internal static class FileStorage
{
    public static void AddFileStorage(this IHostApplicationBuilder builder)
    {
        var options = builder.Services.AddValidated<StorageOptions>(builder.Configuration, StorageOptions.Section);
        builder.Services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(
            new BasicAWSCredentials(options.Name, options.Key),
            new AmazonS3Config
            {
                ServiceURL = options.Address!.ToString(),
                AuthenticationRegion = options.Region,
                ForcePathStyle = true,
                Timeout = options.AnswerWithin,
                MaxErrorRetry = options.Retries,
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            }));
        builder.Services.AddSingleton<IFileStore, S3FileStore>();
        builder.Services.AddHostedService<StorageWatch>();
        builder.Services.AddSingleton<FileSweep>();
        builder.Services.AddHostedService(services => services.GetRequiredService<FileSweep>());
        builder.Services.AddHealthChecks().AddCheck<StorageCheck>("storage", HealthStatus.Degraded);
    }
}

internal sealed class StorageCheck(IAmazonS3 storage, StorageOptions options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await storage.ListObjectsV2Async(
                new() { BucketName = options.Places[FilePlace.Incoming], MaxKeys = 1 }, cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is AmazonClientException or HttpRequestException or TaskCanceledException)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, exception.Message);
        }
    }
}
