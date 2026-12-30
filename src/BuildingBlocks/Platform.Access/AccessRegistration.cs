using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access.Contracts.Events;
using Platform.Application;
using Platform.Domain;
using Platform.Messaging;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Access;

public sealed class AccessOptions
{
    public const string Section = "Access";

    [Required]
    public TimeSpan? KeepEndedSessions { get; set; }
}

public static class AccessRegistration
{
    public static IHostApplicationBuilder AddAccess<TContext>(
        this IHostApplicationBuilder builder,
        IReadOnlyList<string> permissions)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddValidated<AccessOptions>(builder.Configuration, AccessOptions.Section);
        builder.Services.AddScoped<IKnownRights, KnownRights<TContext>>();
        builder.Services.AddScoped<IPermissionChecker, KnownRights<TContext>>();
        builder.Services.AddScoped<IStaffFinder, KnownRights<TContext>>();
        builder.Services.AddScoped<IOpenSessions, KnownRights<TContext>>();
        builder.Services.AddScoped<IAuditTrail, SharedAuditTrail>();
        builder.Services.AddSingleton(new OwnPermissions(permissions));
        builder.Services.AddHostedService<RightsAnnouncer>();
        return builder;
    }
}

public sealed record OwnPermissions(IReadOnlyList<string> Names);

internal sealed class RightsAnnouncer(OwnPermissions permissions, IServiceScopeFactory scopes, MessagingOptions messaging)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async _ =>
            {
                await publisher.PublishAsync(new RightsDeclared(messaging.Service, permissions.Names), messaging.Service);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
