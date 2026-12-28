using Platform.Application;

namespace Platform.Accounts.Infrastructure.Access;

internal sealed class ClosedPermissions : IPermissionChecker
{
    public Task<bool> IsAllowedAsync(Guid accountId, string permission, CancellationToken cancellationToken) =>
        Task.FromResult(false);
}
