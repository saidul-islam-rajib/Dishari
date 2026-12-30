using Platform.Domain;

namespace Platform.Identity.Domain.People;

public readonly record struct PersonId(Guid Value) : IEntityId<PersonId>
{
    public static PersonId From(Guid value) => new(value);
}

public static class PersonErrorCodes
{
    public const string Unknown = "people.unknown";
    public const string IsSelf = "people.is_self";
    public const string NameFixed = "people.name_fixed";
}

public sealed class Person : AggregateRoot<PersonId>
{
    public Person(PersonId id, byte[] nameContent)
        : base(id) => NameContent = nameContent;

    private Person()
    {
    }

    public Guid AccountId => Id.Value;

    public byte[] NameContent { get; private set; } = [];

    public bool? IsWoman { get; private set; }

    public PersonStanding Standing { get; private set; } = PersonStanding.None;

    public int Version { get; private set; }

    public bool Stand(PersonStanding standing)
    {
        if (Standing == standing)
        {
            return false;
        }

        Standing = standing;
        Version++;
        return true;
    }

    public void Rename(byte[] nameContent) => NameContent = nameContent;

    public void Mark(bool? isWoman) => IsWoman = isWoman;
}
