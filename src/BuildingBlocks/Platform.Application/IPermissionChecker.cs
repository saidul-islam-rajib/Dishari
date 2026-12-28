namespace Platform.Application;

public interface IPermissionChecker
{
    Task<bool> IsAllowedAsync(Guid accountId, string permission, CancellationToken cancellationToken);
}
