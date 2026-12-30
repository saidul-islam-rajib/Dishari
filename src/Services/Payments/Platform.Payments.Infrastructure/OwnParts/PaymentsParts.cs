using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Domain.Cards;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Debts;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Domain.Payouts;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.OwnParts;

internal sealed class PaymentsParts(PaymentsContext context, PlaceDesk places) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } =
    [
        typeof(Charge),
        typeof(FinishedOrder),
        typeof(EarnerFine),
        typeof(Refund),
        typeof(Payout),
        typeof(PayoutPlace),
        typeof(SavedCard),
        typeof(DebtStand),
    ];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["payments"] = await context.Charges
                .Where(charge => charge.PayerId == accountId)
                .OrderBy(charge => charge.MadeAt)
                .Select(charge => new { charge.Kind, charge.OrderId, charge.Paisa, charge.State, charge.Way, charge.MadeAt, charge.EndedAt })
                .ToListAsync(cancellationToken),
            ["paidTrips"] = await context.FinishedOrders
                .Where(order => order.PayerId == accountId)
                .OrderBy(order => order.FinishedAt)
                .Select(order => new
                {
                    order.Kind,
                    order.OrderId,
                    order.FinishedAt,
                    order.IsCash,
                    order.Parts.Price,
                    order.Parts.CompanyPart,
                    order.Parts.FineCredit,
                    order.Parts.Tip,
                    order.FinesPaisa,
                })
                .ToListAsync(cancellationToken),
            ["earnedTrips"] = await context.FinishedOrders
                .Where(order => order.EarnerId == accountId)
                .OrderBy(order => order.FinishedAt)
                .Select(order => new
                {
                    order.Kind,
                    order.OrderId,
                    order.FinishedAt,
                    order.IsCash,
                    order.Parts.Price,
                    order.Parts.Fee,
                    order.Parts.Tip,
                    order.Check,
                })
                .ToListAsync(cancellationToken),
            ["fines"] = await context.EarnerFines
                .Where(fine => fine.EarnerId == accountId)
                .OrderBy(fine => fine.GivenAt)
                .Select(fine => new { fine.Paisa, fine.State, fine.GivenAt, fine.EndedAt })
                .ToListAsync(cancellationToken),
            ["refunds"] = await context.Refunds
                .Where(refund => refund.PersonId == accountId)
                .OrderBy(refund => refund.MadeAt)
                .Select(refund => new { refund.Kind, refund.OrderId, refund.Paisa, refund.Cause, refund.State, refund.MadeAt, refund.EndedAt })
                .ToListAsync(cancellationToken),
            ["payouts"] = await context.Payouts
                .Where(payout => payout.AccountId == accountId)
                .OrderBy(payout => payout.MadeAt)
                .Select(payout => new { payout.Paisa, payout.State, payout.Way, payout.LastDigits, payout.MadeAt, payout.EndedAt })
                .ToListAsync(cancellationToken),
            ["payoutPlaces"] = (await context.PayoutPlaces.AsNoTracking()
                    .Where(place => place.AccountId == accountId && place.EndedAt == null)
                    .OrderBy(place => place.AddedAt)
                    .ToListAsync(cancellationToken))
                .Select(place => new { Receiver = places.ReadReceiver(place), place.AddedAt, place.UsableAt }),
            ["cards"] = await context.SavedCards
                .Where(card => card.AccountId == accountId && card.RemovedAt == null)
                .OrderBy(card => card.SavedAt)
                .Select(card => new { card.Way, card.LastDigits, card.SavedAt })
                .ToListAsync(cancellationToken),
            ["feesOwed"] = await context.DebtStands
                .Where(stand => stand.Id == new DebtStandId(accountId))
                .Select(stand => new { stand.IsOver, stand.ChangedAt })
                .ToListAsync(cancellationToken),
        };
}
