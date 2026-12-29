using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Platform.Domain;

namespace Platform.Persistence;

public abstract class ServiceContext(DbContextOptions options, Assembly domain, Assembly configurations) : DbContext(options)
{
    private const string VersionProperty = "RowVersion";
    private const string VersionColumn = "xmin";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        foreach (var type in domain.GetTypes().Where(type => type.IsValueType && type.IsAssignableTo(typeof(IEntityId))))
        {
            configurationBuilder.Properties(type).HaveConversion(typeof(EntityIdConverter<>).MakeGenericType(type));
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(configurations);

        foreach (var entity in modelBuilder.Model.GetEntityTypes().ToArray())
        {
            if (entity.ClrType.IsAssignableTo(typeof(IAggregateRoot)))
            {
                modelBuilder.Entity(entity.ClrType).Ignore(nameof(IAggregateRoot.DomainEvents));
                modelBuilder.Entity(entity.ClrType).Property<uint>(VersionProperty).HasColumnName(VersionColumn).IsRowVersion();
            }

            UseReadableNames(entity);
        }
    }

    private static void UseReadableNames(IMutableEntityType entity)
    {
        if (entity.GetTableName() is { } table)
        {
            entity.SetTableName(ToSnakeCase(table));
        }

        foreach (var property in ListProperties(entity))
        {
            property.SetColumnName(ToSnakeCase(property.GetColumnName()));
        }

        foreach (var key in entity.GetKeys())
        {
            key.SetName(ToSnakeCase(key.GetName()!));
        }

        foreach (var key in entity.GetForeignKeys())
        {
            key.SetConstraintName(ToSnakeCase(key.GetConstraintName()!));
        }

        foreach (var index in entity.GetIndexes())
        {
            index.SetDatabaseName(ToSnakeCase(index.GetDatabaseName()!));
        }
    }

    private static IEnumerable<IMutableProperty> ListProperties(IMutableTypeBase type) =>
        type.GetProperties().Concat(type.GetComplexProperties().SelectMany(part => ListProperties(part.ComplexType)));

    private static string ToSnakeCase(string name) => string.Join(
        '_',
        name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(JsonNamingPolicy.SnakeCaseLower.ConvertName));
}
