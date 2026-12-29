using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Application.Uploads;

namespace Platform.Evidence.Application;

public static class EvidenceApplication
{
    public static IServiceCollection AddEvidenceApplication(this IServiceCollection services) =>
        services
            .AddUseCases(typeof(EvidenceApplication).Assembly)
            .AddSingleton<StorageMeter>()
            .AddScoped<FileRemover>()
            .AddScoped<FileViewer>()
            .AddScoped<SenderCheck>()
            .AddScoped<StorageRoom>()
            .AddScoped<UploadLimits>()
            .AddScoped<UploadReader>();
}
