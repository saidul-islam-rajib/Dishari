using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Messaging;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Cards;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Checks;
using Platform.Payments.Application.Company;
using Platform.Payments.Application.Debts;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Application.Leaving;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Application.Statements;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Application.Ways;
using Platform.Payments.Contracts;
using Platform.Payments.Infrastructure.Bank;
using Platform.Payments.Infrastructure.Book;
using Platform.Payments.Infrastructure.Cards;
using Platform.Payments.Infrastructure.Charges;
using Platform.Payments.Infrastructure.Checks;
using Platform.Payments.Infrastructure.Company;
using Platform.Payments.Infrastructure.Debts;
using Platform.Payments.Infrastructure.Earnings;
using Platform.Payments.Infrastructure.Leaving;
using Platform.Payments.Infrastructure.OwnParts;
using Platform.Payments.Infrastructure.Payouts;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Infrastructure.Refunds;
using Platform.Payments.Infrastructure.Statements;
using Platform.Payments.Infrastructure.Transfers;
using Platform.Payments.Infrastructure.Ways;
using Platform.Persistence;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Payments.Infrastructure;

public static class PaymentsInfrastructure
{
    public static IHostApplicationBuilder AddPayments(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddPaymentsApplication();
        builder.Services.AddDbContextWithWolverineIntegration<PaymentsContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<PaymentsContext>();
        builder.AddMessaging<PaymentsContext>(
            [typeof(PaymentsContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(ChargeWanted).Assembly, typeof(AccountDeleted).Assembly],
            [typeof(PaymentsInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddScoped<IBookStore, BookStore>();
        builder.Services.AddSingleton<IPayWays, PayWayFile>();
        builder.Services.AddScoped<ITransferStore, TransferStore>();
        builder.Services.AddScoped<ICompanyAccountStore, CompanyAccountStore>();
        builder.Services.AddValidated<AskingOptions>(builder.Configuration, AskingOptions.Section);
        builder.Services.AddSingleton<IPauses, Pauses>();
        builder.Services.AddRepeatedWork<TransferWatch>();
        builder.Services.AddSingleton<IAskingTimes, AskingTimes>();
        builder.Services.AddScoped<IChargeStore, ChargeStore>();
        builder.Services.AddScoped<IRefundStore, RefundStore>();
        builder.Services.AddRepeatedWork<ChargeWatch>();
        builder.Services.AddScoped<IEarningStore, EarningStore>();
        builder.Services.AddScoped<IDebtStore, DebtStore>();
        builder.Services.AddValidated<DebtOptions>(builder.Configuration, DebtOptions.Section);
        builder.Services.AddSingleton<IDebtTimes, DebtTimes>();
        builder.Services.AddRepeatedWork<DebtWatch>();
        builder.Services.AddScoped<IPlaceStore, PlaceStore>();
        builder.Services.AddScoped<IPayoutStore, PayoutStore>();
        builder.Services.AddValidated<PayoutOptions>(builder.Configuration, PayoutOptions.Section);
        builder.Services.AddRepeatedWork<PayoutWatch>();
        builder.Services.AddScoped<IStatementStore, StatementStore>();
        builder.Services.AddScoped<IPaymentRows, PaymentRows>();
        builder.Services.AddScoped<IReceiptStore, ReceiptStore>();
        builder.Services.AddScoped<ILeavingStore, LeavingStore>();
        builder.Services.AddScoped<ICleaner, MoneyCleaner>();
        builder.Services.AddValidated<CleaningOptions>(builder.Configuration, CleaningOptions.Section);
        builder.Services.AddRepeatedWork<CleaningService>();
        builder.Services.AddValidated<LeavingOptions>(builder.Configuration, LeavingOptions.Section);
        builder.Services.AddRepeatedWork<LeavingWatch>();
        builder.Services.AddScoped<ICheckStore, CheckStore>();
        builder.Services.AddValidated<CheckOptions>(builder.Configuration, CheckOptions.Section);
        builder.Services.AddRepeatedWork<CheckWatch>();
        builder.Services.AddScoped<ICardStore, CardStore>();
        builder.Services.AddRepeatedWork<CardWatch>();
        builder.Services.AddSingleton<IBankRules, BankRuleFile>();
        builder.Services.AddScoped<IBankLineStore, BankLineStore>();
        builder.AddPaymentCompany();
        builder.Services.AddOwnParts<PaymentsParts>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        builder.AddCalendar();
        builder.AddSettings<PaymentsContext>(typeof(PaymentsInfrastructure).Assembly);
        builder.AddAccess<PaymentsContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
