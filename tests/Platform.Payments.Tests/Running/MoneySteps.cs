using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Payments.Api.Pretend;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Company;
using Platform.Payments.Infrastructure.Charges;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Infrastructure.Transfers;
using Platform.Payments.Tests.Company;
using Platform.Testing;

namespace Platform.Payments.Tests.Running;

internal static class MoneySteps
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static Task SendMoneyAsync(this PaymentsApp app) =>
        app.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<TransferWatch>().Single().RunOnceAsync(Token);

    public static Task AskCompanyAsync(this PaymentsApp app) =>
        app.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<ChargeWatch>().Single().RunOnceAsync(Token);

    public static Task HearAsync<TConsumer, TEvent>(this PaymentsApp app, TEvent heard)
        where TConsumer : IEventConsumer<TEvent>
        where TEvent : class =>
        ActivatorUtilities.CreateInstance<TConsumer>(app.Services).HandleAsync(heard, Token);

    public static Task PlayAsync(this PaymentsApp app, ChargeView charge, PretendDeed deed)
    {
        ArgumentNullException.ThrowIfNull(charge);
        return app.PlayAsync(Guid.Parse(charge.Page!.Segments[^1]), deed);
    }

    public static async Task PlayAsync(this PaymentsApp app, Guid number, PretendDeed deed)
    {
        using var page = app.CreateClient();
        (await page.PostAsJsonAsync($"/pretend/{number}", new PretendPlay(deed), Responses.Format, Token)).EnsureSuccessStatusCode();
    }

    public static async Task OpenCompanyAsync(this PaymentsApp app)
    {
        using var first = CompanyAccountTests.Team(app);
        using var second = CompanyAccountTests.Team(app);
        await app.OpenCompanyAsync(first, second);
    }

    public static async Task OpenCompanyAsync(this PaymentsApp app, HttpClient first, HttpClient second, string number = "1234567891")
    {
        var room = await first.DoAsync<CompanyRoom>(CompanyAccountTests.Path, CompanyAccountTests.Ask(number));
        await second.DoAsync<CompanyRoom>($"{CompanyAccountTests.Path}/approve", new ApproveCompanyAccount(room.Accounts[0].Id));
        await app.SendMoneyAsync();
    }
}
