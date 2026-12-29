using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Uploads;

namespace Platform.Evidence.Application;

public static class EvidenceApplication
{
    public static IServiceCollection AddEvidenceApplication(this IServiceCollection services) =>
        services
            .AddUseCases(typeof(EvidenceApplication).Assembly)
            .AddScoped<UploadLimits>()
            .AddScoped<UploadReader>();
}
