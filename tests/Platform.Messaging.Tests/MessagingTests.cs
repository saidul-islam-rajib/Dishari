using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Sample.Contracts.Events;
using Platform.Testing;
using Wolverine.Configuration;

namespace Platform.Messaging.Tests;

public sealed class MessagingTests(BrokerFixture broker) : IClassFixture<BrokerFixture>
{
    private static readonly string _topic = EventNames.TopicOf(typeof(NoteSaved));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Saved_notes_arrive_once_and_in_order()
    {
        await using var service = await StartAsync();
        var notes = Create(20, "ordered");

        foreach (var note in notes)
        {
            (await service.SaveAsync([note], Token)).Succeeded.ShouldBeTrue();
        }

        (await ArrivedAsync(service, notes)).ShouldBeTrue();
        (await ReadNumbersAsync(service, notes)).ShouldBe(Enumerable.Range(0, 20));
    }

    [Fact]
    public async Task Failed_work_saves_and_sends_nothing()
    {
        await using var service = await StartAsync();
        var error = new Error("sample.wrong", ErrorKind.Invalid);
        var note = new Note(Guid.CreateVersion7(), "failed", 0);
        var kept = new Note(Guid.CreateVersion7(), "kept", 0);

        (await service.ExecuteAsync((context, _) => FailAsync(context, note), false, Token)).Errors.ShouldBe([error]);
        (await service.ExecuteAsync((context, _) => FailAsync(context, kept), true, Token)).Errors.ShouldBe([error]);

        (await ArrivedAsync(service, [kept])).ShouldBeTrue();
        (await service.ReadAsync(context => context.Notes.Select(entity => entity.Text).ToArrayAsync(Token))).ShouldBe(["kept"]);
        service.Log.Attempts.ShouldNotContain(note.Id.Value);

        Task<Result<Unit>> FailAsync(NotesContext context, Note added)
        {
            context.Notes.Add(added);
            return Task.FromResult<Result<Unit>>(error);
        }
    }

    [Fact]
    public async Task Two_changes_together_keep_only_the_first()
    {
        await using var service = await StartAsync();
        var note = new Note(Guid.CreateVersion7(), "start", 0);
        await service.SaveAsync([note], Token);

        var slower = await service.ExecuteAsync(
            async (context, token) =>
            {
                var copy = await context.Notes.SingleAsync(token);
                var faster = await service.ExecuteAsync(
                    async (other, otherToken) =>
                    {
                        (await other.Notes.SingleAsync(otherToken)).Change("fast");
                        return Unit.Value;
                    },
                    false,
                    token);
                faster.Succeeded.ShouldBeTrue();
                copy.Change("slow");
                return Unit.Value;
            },
            false,
            Token);

        slower.Errors.ShouldBe([new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict)]);
        (await service.ReadAsync(context => context.Notes.SingleAsync(Token))).Text.ShouldBe("fast");
    }

    [Fact]
    public async Task The_same_identifier_twice_is_a_conflict()
    {
        await using var service = await StartAsync();
        var id = Guid.CreateVersion7();
        await service.SaveAsync([new Note(id, "first", 0)], Token);

        var result = await service.SaveAsync([new Note(id, "second", 0)], Token);

        result.Errors.ShouldBe([new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict)]);
    }

    [Fact]
    public async Task A_broken_message_is_set_aside_and_the_next_one_still_arrives()
    {
        await using var service = await StartAsync();
        var broken = new Note(Guid.CreateVersion7(), NoteSavedConsumer.Broken, 0);
        var fine = new Note(Guid.CreateVersion7(), "after", 1);

        await service.SaveAsync([broken], Token);
        await service.SaveAsync([fine], Token);

        (await ArrivedAsync(service, [fine])).ShouldBeTrue();
        (await Eventually.IsTrueAsync(async () => await service.CountSetAsideAsync() > 0, Token)).ShouldBeTrue();
        service.Log.Attempts.Count(id => id == broken.Id.Value).ShouldBe(3);
        (await ReadNumbersAsync(service, [broken])).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_message_saved_before_a_crash_arrives_after_the_restart()
    {
        var database = await SampleService.CreateDatabaseAsync(broker, Token);
        var note = new Note(Guid.CreateVersion7(), "before the crash", 0);

        await using (var first = await SampleService.StartAsync(broker, database, Token))
        {
            await broker.Kafka.PauseAsync(Token);
            await first.SaveAsync([note], Token);
        }

        await broker.Kafka.UnpauseAsync(Token);
        await using var second = await SampleService.StartAsync(broker, database, Token);

        (await ArrivedAsync(second, [note])).ShouldBeTrue();
    }

    [Fact]
    public async Task Messages_wait_while_kafka_is_off_and_arrive_when_it_returns()
    {
        await using var service = await StartAsync();
        var notes = Create(3, "waiting");

        await broker.Kafka.PauseAsync(Token);
        var saved = await service.SaveAsync(notes, Token);
        await broker.Kafka.UnpauseAsync(Token);

        saved.Succeeded.ShouldBeTrue();
        (await ArrivedAsync(service, notes)).ShouldBeTrue();
        (await ReadNumbersAsync(service, notes)).ShouldBe([0, 1, 2]);
    }

    [Fact]
    public async Task The_same_message_twice_is_handled_once_and_an_unreadable_one_is_skipped()
    {
        await using var service = await StartAsync();
        var note = new Note(Guid.CreateVersion7(), "twice", 0);
        var next = new Note(Guid.CreateVersion7(), "next", 1);
        await service.SaveAsync([note], Token);
        (await ArrivedAsync(service, [note])).ShouldBeTrue();

        await RawTopic.RepeatLastAsync(broker.Kafka.GetBootstrapAddress(), _topic, note.Id.Value.ToString(), Token);
        await RawTopic.SendUnreadableAsync(broker.Kafka.GetBootstrapAddress(), _topic, Token);
        await service.SaveAsync([next], Token);

        (await ArrivedAsync(service, [next])).ShouldBeTrue();
        service.Log.Attempts.Count(id => id == note.Id.Value).ShouldBe(1);
    }

    [Fact]
    public async Task A_consumer_that_cannot_be_built_stops_the_start()
    {
        var database = await SampleService.CreateDatabaseAsync(broker, Token);

        var failure = await Should.ThrowAsync<InvalidServiceLocationException>(() => SampleService.StartAsync(
            broker,
            database,
            Token,
            services => services.AddScoped(_ => new HandlerLog())));

        failure.Message.ShouldContain(nameof(HandlerLog));
    }

    private async Task<SampleService> StartAsync() =>
        await SampleService.StartAsync(broker, await SampleService.CreateDatabaseAsync(broker, Token), Token);

    private static Note[] Create(int count, string text) =>
        [.. Enumerable.Range(0, count).Select(number => new Note(Guid.CreateVersion7(), text, number))];

    private static async Task<bool> ArrivedAsync(SampleService service, IReadOnlyList<Note> notes) =>
        await Eventually.IsTrueAsync(async () => (await ReadNumbersAsync(service, notes)).Length >= notes.Count, Token);

    private static Task<int[]> ReadNumbersAsync(SampleService service, IReadOnlyList<Note> notes)
    {
        var ids = notes.Select(note => note.Id.Value).ToArray();

        return service.ReadAsync(context => context.Received
            .Where(received => ids.Contains(received.NoteId))
            .OrderBy(received => received.Id)
            .Select(received => received.Number)
            .ToArrayAsync(Token));
    }
}
