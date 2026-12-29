using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Infrastructure.Access;

public sealed class DeclaredPermission
{
    public required string Service { get; init; }

    public required string Name { get; init; }
}

internal sealed class DeclaredPermissionMapping : IEntityTypeConfiguration<DeclaredPermission>
{
    public void Configure(EntityTypeBuilder<DeclaredPermission> builder) =>
        builder.ToTable("DeclaredPermissions").HasKey(permission => new { permission.Service, permission.Name });
}

public sealed class PermissionCatalog(AccountsContext context) : IPermissionCatalog
{
    private static readonly IReadOnlyList<string> _own = PermissionNames.ReadFrom(typeof(Permissions));

    public async Task<IReadOnlyList<string>> ReadAsync(CancellationToken cancellationToken)
    {
        var declared = await context.DeclaredPermissions.AsNoTracking()
            .Select(permission => permission.Name)
            .ToListAsync(cancellationToken);
        return [.. _own.Union(declared).Order(StringComparer.Ordinal)];
    }

    public async Task DeclareAsync(RightsDeclared declared, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(declared);
        var known = await context.DeclaredPermissions
            .Where(permission => permission.Service == declared.Service)
            .ToListAsync(cancellationToken);
        context.RemoveRange(known.Where(permission => !declared.Permissions.Contains(permission.Name)));
        context.AddRange(declared.Permissions.Distinct().Except(known.Select(permission => permission.Name))
            .Select(name => new DeclaredPermission { Service = declared.Service, Name = name }));
    }
}

public sealed class RightsIntake(IServiceScopeFactory scopes)
{
    public async Task StoreAsync(RightsDeclared declared, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await services.GetRequiredService<PermissionCatalog>().DeclareAsync(declared, token);
                await services.GetRequiredService<RightsAnnouncer>().AnnounceAsync(token);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }
}

public sealed class DeclaredRightsConsumer(RightsIntake intake) : IEventConsumer<RightsDeclared>
{
    public Task HandleAsync(RightsDeclared integrationEvent, CancellationToken cancellationToken) =>
        intake.StoreAsync(integrationEvent, cancellationToken);
}
