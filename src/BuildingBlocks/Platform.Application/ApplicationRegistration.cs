using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Platform.Domain;

namespace Platform.Application;

public static class ApplicationRegistration
{
    public static IServiceCollection AddUseCases(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IIdentifierSource, TimeOrderedIdentifierSource>();
        services.TryAddScoped<AuditRecords>();
        services.TryAddScoped<IDispatcher, Dispatcher>();
        services.TryAddEnumerable(
        [
            ServiceDescriptor.Scoped<IPipelineStep, AuditFailureStep>(),
            ServiceDescriptor.Scoped<IPipelineStep, AccessStep>(),
            ServiceDescriptor.Scoped<IPipelineStep, ValidationStep>(),
            ServiceDescriptor.Scoped<IPipelineStep, TransactionStep>(),
            ServiceDescriptor.Scoped<IPipelineStep, AuditSuccessStep>(),
        ]);

        foreach (var type in assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }))
        {
            Register(services, type, typeof(IRequestHandler<,>));
            Register(services, type, typeof(IValidator<>));
            Register(services, type, typeof(IDomainEventHandler<>));
        }

        return services;
    }

    private static void Register(IServiceCollection services, Type type, Type openService)
    {
        var contracts = type.GetInterfaces()
            .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == openService);

        foreach (var contract in contracts)
        {
            services.AddScoped(contract, type);
        }
    }
}
