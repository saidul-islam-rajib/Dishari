namespace Platform.Application;

public interface IOpenSessions
{
    Task<bool> IsOpenAsync(Guid sessionId, CancellationToken cancellationToken);
}
