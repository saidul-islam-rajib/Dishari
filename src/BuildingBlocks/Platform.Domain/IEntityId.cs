namespace Platform.Domain;

public interface IEntityId
{
    Guid Value { get; }
}

public interface IEntityId<TSelf> : IEntityId
    where TSelf : struct, IEntityId<TSelf>
{
    static abstract TSelf From(Guid value);
}
