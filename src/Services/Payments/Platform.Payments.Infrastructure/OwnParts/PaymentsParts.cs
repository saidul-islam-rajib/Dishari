using Platform.Application;

namespace Platform.Payments.Infrastructure.OwnParts;

internal sealed class PaymentsParts : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [];

    public Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, object>>(new Dictionary<string, object>());
}
