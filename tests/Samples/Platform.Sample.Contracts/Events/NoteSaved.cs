namespace Platform.Sample.Contracts.Events;

public sealed record NoteSaved(Guid NoteId, string Text, int Number);
