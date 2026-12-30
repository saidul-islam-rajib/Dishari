namespace Platform.Evidence.Application.Files;

public enum FilePlace
{
    Incoming,
    Checked,
    Locked,
    Models,
}

public sealed record StoredPart(int Number, string Mark);

public sealed record OpenedFile(Stream Content, string Kind, long Length, long Total) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Content.DisposeAsync();
}

public sealed record FileRange(long From, long? To);

public interface IFileStore
{
    Task<string> StartAsync(string key, string kind, CancellationToken cancellationToken);

    Task<StoredPart> KeepPartAsync(
        string key, string upload, int number, Stream content, long length, CancellationToken cancellationToken);

    Task FinishAsync(string key, string upload, IReadOnlyCollection<StoredPart> parts, CancellationToken cancellationToken);

    Task CancelAsync(string key, string upload, CancellationToken cancellationToken);

    Task<OpenedFile?> OpenAsync(FilePlace place, string key, FileRange? range, CancellationToken cancellationToken);

    Task KeepAsync(FilePlace place, string key, string kind, Stream content, CancellationToken cancellationToken);

    Task LockAsync(FilePlace from, string key, CancellationToken cancellationToken);

    Task DeleteAsync(FilePlace place, string key, CancellationToken cancellationToken);
}
