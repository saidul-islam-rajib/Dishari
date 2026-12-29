using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;

namespace Platform.Evidence.Application;

public static class EvidenceApplication
{
    public static IServiceCollection AddEvidenceApplication(this IServiceCollection services) =>
        services
            .AddUseCases(typeof(EvidenceApplication).Assembly)
            .AddSingleton<StorageMeter>()
            .AddScoped<StorageRoom>()
            .AddScoped<UploadLimits>()
            .AddScoped<UploadReader>();
}
