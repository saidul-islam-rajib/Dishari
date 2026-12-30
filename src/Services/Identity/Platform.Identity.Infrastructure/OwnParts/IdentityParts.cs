using Platform.Application;

namespace Platform.Identity.Infrastructure.OwnParts;

internal sealed class IdentityParts : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [];

    public Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, object>>(new Dictionary<string, object>());
}
