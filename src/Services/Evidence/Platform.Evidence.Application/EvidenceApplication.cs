using Microsoft.Extensions.DependencyInjection;
using Platform.Application;

namespace Platform.Evidence.Application;

public static class EvidenceApplication
{
    public static IServiceCollection AddEvidenceApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(EvidenceApplication).Assembly);
}
