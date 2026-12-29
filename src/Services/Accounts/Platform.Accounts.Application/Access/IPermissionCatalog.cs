namespace Platform.Accounts.Application.Access;

public interface IPermissionCatalog
{
    Task<IReadOnlyList<string>> ReadAsync(CancellationToken cancellationToken);
}
