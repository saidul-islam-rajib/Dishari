namespace Platform.Domain;

public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : struct, IEntityId
{
    protected Entity(TId id)
    {
        if (id.Value == Guid.Empty)
        {
            throw new ArgumentException("An entity needs an identifier.", nameof(id));
        }

        Id = id;
    }

    protected Entity()
    {
    }

    public TId Id { get; private init; }

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) => Equals(left, right);

    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !Equals(left, right);

    public bool Equals(Entity<TId>? other) =>
        other is not null && GetType() == other.GetType() && Id.Equals(other.Id);

    public override bool Equals(object? obj) => Equals(obj as Entity<TId>);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
