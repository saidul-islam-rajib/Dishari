using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Payments.Domain;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Cards;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Checks;
using Platform.Payments.Domain.Company;
using Platform.Payments.Domain.Debts;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Domain.Leaving;
using Platform.Payments.Domain.Payouts;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Domain.Transfers;
using Platform.Payments.Infrastructure.Payouts;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Payments.Infrastructure.Persistence;

public sealed class PaymentsContext(DbContextOptions<PaymentsContext> options)
    : ServiceContext(options, PaymentsDomain.Assembly, typeof(PaymentsContext).Assembly)
{
    internal DbSet<Booking> Bookings => Set<Booking>();

    internal DbSet<BookingLine> BookingLines => Set<BookingLine>();

    internal DbSet<Transfer> Transfers => Set<Transfer>();

    internal DbSet<CompanyAccount> CompanyAccounts => Set<CompanyAccount>();

    internal DbSet<PretendPayment> PretendPayments => Set<PretendPayment>();

    internal DbSet<Charge> Charges => Set<Charge>();

    internal DbSet<ChargeTry> ChargeTries => Set<ChargeTry>();

    internal DbSet<Refund> Refunds => Set<Refund>();

    internal DbSet<BankLine> BankLines => Set<BankLine>();

    internal DbSet<SavedCard> SavedCards => Set<SavedCard>();

    internal DbSet<FinishedOrder> FinishedOrders => Set<FinishedOrder>();

    internal DbSet<PayerFine> PayerFines => Set<PayerFine>();

    internal DbSet<EarnerFine> EarnerFines => Set<EarnerFine>();

    internal DbSet<DebtStand> DebtStands => Set<DebtStand>();

    internal DbSet<PayoutPlace> PayoutPlaces => Set<PayoutPlace>();

    internal DbSet<Payout> Payouts => Set<Payout>();

    internal DbSet<PayoutDay> PayoutDays => Set<PayoutDay>();

    internal DbSet<ClosedAccount> ClosedAccounts => Set<ClosedAccount>();

    internal DbSet<Difference> Differences => Set<Difference>();

    internal DbSet<CheckedDay> CheckedDays => Set<CheckedDay>();

    internal DbSet<MoneyStand> MoneyStands => Set<MoneyStand>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
