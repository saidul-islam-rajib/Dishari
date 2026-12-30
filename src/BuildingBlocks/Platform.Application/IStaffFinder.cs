namespace Platform.Application;

public interface IStaffFinder
{
    Task<IReadOnlyList<Guid>> ListAllowedAsync(string permission, CancellationToken cancellationToken);
}
