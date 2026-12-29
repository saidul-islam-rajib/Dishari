using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Platform.Domain;

namespace Platform.Persistence;

public sealed class EntityIdConverter<TId>() : ValueConverter<TId, Guid>(id => id.Value, value => Create(value))
    where TId : struct, IEntityId<TId>
{
    private static TId Create(Guid value) => TId.From(value);
}
