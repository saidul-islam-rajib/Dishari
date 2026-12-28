using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Domain;
using Platform.Sample.Contracts.Events;

namespace Platform.Messaging.Tests;

public readonly record struct NoteId(Guid Value) : IEntityId;

public sealed record NoteWritten(Guid EventId, DateTimeOffset OccurredAt, Note Note) : DomainEvent(EventId, OccurredAt);

public sealed class Note : AggregateRoot<NoteId>
{
    public Note(Guid id, string text, int number)
        : base(new NoteId(id))
    {
        Text = text;
        Number = number;
        Raise(new NoteWritten(Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, this));
    }

    private Note()
    {
    }

    public string Text { get; private set; } = string.Empty;

    public int Number { get; private set; }

    public void Change(string text) => Text = text;
}

public sealed class ReceivedNote
{
    public long Id { get; init; }

    public Guid NoteId { get; init; }

    public required string Text { get; init; }

    public int Number { get; init; }
}

public sealed class NotesContext(DbContextOptions<NotesContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();

    public DbSet<ReceivedNote> Received => Set<ReceivedNote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Note>(note =>
        {
            note.Property(entity => entity.Id).HasConversion(id => id.Value, value => new NoteId(value));
            note.Property<uint>("Version").IsRowVersion();
            note.Ignore(entity => entity.DomainEvents);
        });
        modelBuilder.Entity<ReceivedNote>();
    }
}

public sealed class PublishWrittenNote(IEventPublisher publisher) : IDomainEventHandler<NoteWritten>
{
    public Task HandleAsync(NoteWritten domainEvent, CancellationToken cancellationToken) => publisher.PublishAsync(
        new NoteSaved(domainEvent.Note.Id.Value, domainEvent.Note.Text, domainEvent.Note.Number),
        "one-key");
}

public sealed class HandlerLog
{
    public ConcurrentQueue<Guid> Attempts { get; } = [];
}

public sealed class NoteSavedConsumer(NotesContext context, HandlerLog log) : IEventConsumer<NoteSaved>
{
    public const string Broken = "broken";

    public async Task HandleAsync(NoteSaved integrationEvent, CancellationToken cancellationToken)
    {
        log.Attempts.Enqueue(integrationEvent.NoteId);
        context.Received.Add(new ReceivedNote
        {
            NoteId = integrationEvent.NoteId,
            Text = integrationEvent.Text,
            Number = integrationEvent.Number,
        });

        if (integrationEvent.Text == Broken)
        {
            await context.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException(Broken);
        }
    }
}
