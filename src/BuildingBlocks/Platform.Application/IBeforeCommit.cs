namespace Platform.Application;

public interface IBeforeCommit
{
    Task PrepareAsync(CancellationToken cancellationToken);
}
