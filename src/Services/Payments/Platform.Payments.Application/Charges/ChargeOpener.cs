using Platform.Domain;
using Platform.Payments.Application.Ways;
using Platform.Payments.Domain.Charges;

namespace Platform.Payments.Application.Charges;

public sealed class ChargeOpener(IChargeStore charges, IPayWays ways, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task OpenAsync(
        string kind, Guid orderId, Guid payerId, long paisa, DateTimeOffset lastMoment, CancellationToken cancellationToken)
    {
        if (ways.Orders.All(order => order.Key != kind))
        {
            throw new ArgumentException($"Orders of the kind {kind} are not known.", nameof(kind));
        }

        if (await charges.FindAsync(kind, orderId, payerId, cancellationToken) is null)
        {
            charges.Add(new Charge(
                new ChargeId(identifiers.Next()), kind, orderId, payerId, paisa, lastMoment, clock.GetUtcNow()));
        }
    }
}
