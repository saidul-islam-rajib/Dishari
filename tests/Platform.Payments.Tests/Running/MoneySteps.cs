using Microsoft.Extensions.DependencyInjection;
using Platform.Payments.Application.Company;
using Platform.Payments.Infrastructure.Transfers;
using Platform.Payments.Tests.Company;

namespace Platform.Payments.Tests.Running;

internal static class MoneySteps
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static Task SendMoneyAsync(this PaymentsApp app) =>
        app.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<TransferWatch>().Single().RunOnceAsync(Token);

    public static async Task OpenCompanyAsync(this PaymentsApp app, HttpClient first, HttpClient second, string number = "1234567891")
    {
        var room = await first.DoAsync<CompanyRoom>(CompanyAccountTests.Path, CompanyAccountTests.Ask(number));
        await second.DoAsync<CompanyRoom>($"{CompanyAccountTests.Path}/approve", new ApproveCompanyAccount(room.Accounts[0].Id));
        await app.SendMoneyAsync();
    }
}
