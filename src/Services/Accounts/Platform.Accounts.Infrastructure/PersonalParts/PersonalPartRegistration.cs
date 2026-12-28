using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.PersonalParts;

namespace Platform.Accounts.Infrastructure.PersonalParts;

internal static class PersonalPartRegistration
{
    public static void AddPersonalParts(this IServiceCollection services)
    {
        foreach (var part in typeof(PersonalPartRegistration).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IPersonalPart)))
            .OrderBy(type => type.Name, StringComparer.Ordinal))
        {
            services.AddScoped(typeof(IPersonalPart), part);
        }
    }
}
