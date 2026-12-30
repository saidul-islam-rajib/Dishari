using Platform.Domain;

namespace Platform.Rides.Domain.Trips;

public readonly record struct CustomerId(Guid Value) : IEntityId<CustomerId>
{
    public static CustomerId From(Guid value) => new(value);
}

public sealed class Customer : AggregateRoot<CustomerId>
{
    public Customer(CustomerId id)
        : base(id)
    {
    }

    private Customer()
    {
    }

    public bool IsChecked { get; private set; }

    public bool? IsWoman { get; private set; }

    public int CheckVersion { get; private set; }

    public int Rides { get; private set; }

    public int Version { get; private set; } = 1;

    public void Learn(bool isChecked, bool? isWoman, int version)
    {
        if (version <= CheckVersion)
        {
            return;
        }

        (IsChecked, IsWoman, CheckVersion) = (isChecked, isWoman, version);
        Version++;
    }

    public void CountRide()
    {
        Rides++;
        Version++;
    }
}
