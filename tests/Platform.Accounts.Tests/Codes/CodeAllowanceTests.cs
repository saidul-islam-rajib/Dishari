using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Tests.Running;
using Platform.Testing;

namespace Platform.Accounts.Tests.Codes;

public sealed class CodeAllowanceTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    [Fact]
    public async Task Many_phones_and_numbers_together_stay_within_the_limit_for_everybody()
    {
        const int limit = 10;
        await app.ChangeSettingAsync(AccountSettings.AllCodesPerHour, $"{limit}");
        using var counted = new MetricCollector<long>(
            app.Services.GetRequiredService<IMeterFactory>(), CodeMeter.MeterName, CodeMeter.StoppedName);
        var guests = await Task.WhenAll(Enumerable.Range(0, limit + 3).Select(_ => Guest.CreateAsync(app)));
        counted.RecordObservableInstruments();
        counted.LastMeasurement!.Value.ShouldBe(0);

        var answers = await Task.WhenAll(guests.Select(guest => guest.AskAsync(Guest.NewNumber())));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(limit);

        foreach (var refused in answers.Where(answer => !answer.IsSuccessStatusCode))
        {
            (await refused.ReadCodesAsync()).ShouldBe([CodeErrorCodes.TooManyRequests]);
        }

        counted.RecordObservableInstruments();
        counted.LastMeasurement.Value.ShouldBe(3);
        app.Clock.Move(TimeSpan.FromHours(1));
        (await guests[0].AskAsync(Guest.NewNumber())).EnsureSuccessStatusCode();
    }
}
