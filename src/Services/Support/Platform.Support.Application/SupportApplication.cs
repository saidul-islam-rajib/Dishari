using Microsoft.Extensions.DependencyInjection;
using Platform.Application;

namespace Platform.Support.Application;

public static class SupportApplication
{
    public static IServiceCollection AddSupportApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(SupportApplication).Assembly);
}
