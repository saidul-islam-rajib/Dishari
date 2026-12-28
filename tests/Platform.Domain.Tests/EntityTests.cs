namespace Platform.Domain.Tests;

public sealed class EntityTests
{
    private static readonly SampleId _id = new(Guid.CreateVersion7());

    [Fact]
    public void Entities_with_the_same_identifier_are_equal()
    {
        var first = new Sample(_id, "one");
        var second = new Sample(_id, "two");

        first.ShouldBe(second);
        (first == second).ShouldBeTrue();
        (first != second).ShouldBeFalse();
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }

    [Fact]
    public void Entities_with_another_identifier_or_type_are_different()
    {
        var sample = new Sample(_id, "one");

        sample.Equals(new Sample(new SampleId(Guid.CreateVersion7()), "one")).ShouldBeFalse();
        sample.Equals(new OtherSample(_id)).ShouldBeFalse();
        sample.Equals((object)"one").ShouldBeFalse();
        (sample == null).ShouldBeFalse();
        (null == sample).ShouldBeFalse();
    }

    [Fact]
    public void An_empty_identifier_is_refused()
    {
        Should.Throw<ArgumentException>(() => new Sample(default, "one"));
    }

    [Fact]
    public void Events_keep_their_order_and_can_be_cleared()
    {
        var sample = new Sample(_id, "one");
        sample.DomainEvents.ShouldBeEmpty();

        sample.Rename("two");
        sample.Rename("three");

        sample.DomainEvents.Cast<Renamed>().Select(renamed => renamed.Name).ShouldBe(["two", "three"]);
        sample.ClearDomainEvents();
        sample.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void An_empty_event_is_refused()
    {
        Should.Throw<ArgumentNullException>(() => new Sample(_id, "one").RaiseNothing());
    }

    [Fact]
    public void An_entity_can_be_rebuilt_from_storage_without_events()
    {
        new Sample().DomainEvents.ShouldBeEmpty();
    }

    private readonly record struct SampleId(Guid Value) : IEntityId;

    private sealed record Renamed(Guid EventId, DateTimeOffset OccurredAt, string Name) : DomainEvent(EventId, OccurredAt);

    private sealed class Sample : AggregateRoot<SampleId>
    {
        public Sample()
        {
        }

        public Sample(SampleId id, string name)
            : base(id) => Name = name;

        public string Name { get; private set; } = string.Empty;

        public void Rename(string name)
        {
            Name = name;
            Raise(new Renamed(Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, name));
        }

        public void RaiseNothing() => Raise(null!);
    }

    private sealed class OtherSample(SampleId id) : AggregateRoot<SampleId>(id);
}
