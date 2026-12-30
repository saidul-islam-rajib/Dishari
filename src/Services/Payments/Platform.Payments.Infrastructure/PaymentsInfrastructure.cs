using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Application;
using Platform.Messaging;
using Platform.Payments.Application;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Book;
using Platform.Payments.Contracts;
using Platform.Payments.Infrastructure.Book;
using Platform.Payments.Infrastructure.OwnParts;
using Platform.Payments.Infrastructure.Persistence;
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
            [typeof(PaymentsContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly],
            [typeof(PaymentsInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddScoped<IBookStore, BookStore>();
        builder.Services.AddOwnParts<PaymentsParts>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        builder.AddCalendar();
        builder.AddSettings<PaymentsContext>(typeof(PaymentsInfrastructure).Assembly);
        builder.AddAccess<PaymentsContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
