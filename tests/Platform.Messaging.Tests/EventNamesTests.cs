using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Platform.Sample.Contracts.Events;

namespace Platform.Messaging.Tests;

public sealed class EventNamesTests
{
    [Fact]
    public void Names_follow_the_service_and_not_the_code()
    {
        EventNames.TopicOf(typeof(NoteSaved)).ShouldBe("sample.events");
        EventNames.NameOf(typeof(NoteSaved)).ShouldBe("sample.note-saved");
        EventNames.FindEvents(typeof(NoteSaved).Assembly).ShouldBe([typeof(NoteSaved)]);
    }

    [Fact]
    public void An_event_outside_a_contracts_project_is_refused()
    {
        Should.Throw<ArgumentException>(() => EventNames.TopicOf(typeof(Note)));
    }

    [Theory]
    [InlineData("ConnectionStrings:database", "kafka")]
    [InlineData("ConnectionStrings:kafka", "database")]
    public void A_missing_connection_stops_the_start(string present, string missing)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [present] = "present",
            ["Messaging:Service"] = "sample",
            ["Messaging:Schema"] = "messaging",
            ["Messaging:Partitions"] = "1",
            ["Messaging:ReplicationFactor"] = "1",
            ["Messaging:RetryDelays:0"] = "00:00:01",
            ["Messaging:KeepHandledFor"] = "00:05:00",
        });

        Should.Throw<OptionsValidationException>(() => builder.AddMessaging<NotesContext>(typeof(NoteSaved).Assembly, typeof(NoteSaved).Assembly))
            .Message.ShouldContain(missing);
    }
}
