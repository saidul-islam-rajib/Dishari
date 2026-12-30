using System.Text.Json;
using Platform.Messaging;
using Platform.Orders.Contracts.Events;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class PaymentsChecks(DeployedPlatform platform)
{
    private const string Trip = "trip";
    private const string Way = "bkash";
    private const string Wait = "payments.place_wait_hours";
    private const long Price = 20_000;
    private const long Fee = 2_000;
    private const long GivenBack = 1_000;

    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(2);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_day_of_money_survives_a_crash_and_the_book_ends_even()
    {
        var owner = await platform.OpenOwnerAsync();
        (await Eventually.IsTrueAsync(() => PlatformClient.KnowsSettingAsync(owner.Client, Wait), Token, _limit)).ShouldBeTrue();
        await PlatformClient.ChangeSettingAsync(owner.Client, Wait, "0");
        await Task.Delay(PlatformClient.SettingsArrive, Token);
        await OpenCompanyAccountAsync(owner);
        var customer = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Salma");
        var rider = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Jamal");
        var (payer, earner) = (await ReadIdAsync(customer), await ReadIdAsync(rider));

        var paid = await PayTripAsync(customer, payer);
        await FinishAsync(paid, earner, payer, isCash: false);
        await FinishAsync(Guid.CreateVersion7(), earner, payer, isCash: true);
        await WaitForAsync(rider, "payouts", money => Paisa(money, "owedPaisa") == Price - Fee && Paisa(money, "feesPaisa") == Fee);

        await PostAsync(rider, "payout-places", new { way = Way, number = "01712345678", holder = "Jamal Uddin", fields = new { } });
        await PostAsync(rider, "payouts/ask", new { });
        var after = await WaitForAsync(rider, "payouts", money => PayoutOf(money).GetProperty("state").GetString() == "Sent");
        Paisa(PayoutOf(after), "paisa").ShouldBe(Price - Fee - Fee);
        (Paisa(after, "owedPaisa"), Paisa(after, "feesPaisa")).ShouldBe((0, 0));

        await PostAsync(owner.Client, "admin/refunds", new
        {
            kind = Trip,
            orderId = paid,
            personId = payer,
            paisa = GivenBack,
            reason = "Check",
        });
        await WaitForAsync(customer, $"receipts/{Trip}/{paid}", receipt => Paisa(receipt, "backPaisa") == GivenBack);
        var receipts = await ReadAsync(customer, "receipts");
        receipts.GetProperty("items").GetArrayLength().ShouldBe(2);

        await StandsEvenAsync();
    }

    internal async Task<Guid> OpenOrderAsync(Guid payer)
    {
        var order = Guid.CreateVersion7();
        await SendAsync(new ChargeWanted(Trip, order, payer, Price, DateTimeOffset.UtcNow.AddHours(1)), order);
        return order;
    }

    private async Task<Guid> PayTripAsync(HttpClient customer, Guid payer)
    {
        var order = await OpenOrderAsync(payer);
        await WaitForAsync(customer, $"charges/{Trip}/{order}", charge => Paisa(charge, "paisa") == Price);
        var started = await PostAsync(customer, "charges/pay", new { kind = Trip, orderId = order, way = Way });
        var number = new Uri(started.GetProperty("page").GetString()!).Segments[^1];

        await platform.ComposeAsync("kill", Services.Payments);
        await platform.ComposeAsync("start", Services.Payments);
        await WaitForAsync(customer, $"charges/{Trip}/{order}", charge => charge.GetProperty("state").GetString() == "Open");

        await PostAsync(customer, $"pretend/{number}", new { deed = "Pay" });
        await WaitForAsync(customer, $"charges/{Trip}/{order}", charge => charge.GetProperty("state").GetString() == "Paid");
        return order;
    }

    private async Task OpenCompanyAccountAsync(StaffPerson owner)
    {
        var second = await platform.People.InviteAsync(owner, "Second");
        var role = await PlatformClient.AddRoleAsync(owner, "Money", "money.view", "company_account.change");
        await PlatformClient.GiveAsync(owner, role, second);
        await WaitForAsync(second.Client, "admin/company", _ => true);
        var room = await PostAsync(owner.Client, "admin/company", new
        {
            holder = "Team Sober",
            bank = "Test Bank",
            branch = "Dhanmondi",
            number = "1234567891",
            reason = "Check",
        });
        await PostAsync(second.Client, "admin/company/approve", new { id = room.GetProperty("accounts")[0].GetProperty("id").GetGuid() });
        await WaitForAsync(owner.Client, "admin/company", shown => shown.GetProperty("isReady").GetBoolean());
    }

    private Task FinishAsync(Guid order, Guid earner, Guid payer, bool isCash) => SendAsync(
        new OrderFinished(
            Trip, order, earner, payer, DateTimeOffset.UtcNow, isCash, new OrderParts(Price, 0, Fee, 0, 0), [], null, WaitsForCheck: false),
        order);

    private Task SendAsync(object message, Guid key)
    {
        var type = message.GetType();
        var headers = $"id:{Guid.CreateVersion7()},message-type:{EventNames.NameOf(type)},content-type:application/json";
        var line = $"{headers}|{key}|{JsonSerializer.Serialize(message, type, JsonSerializerOptions.Web)}";
        return platform.ComposeAsync(
            "exec",
            "--no-TTY",
            "--env",
            $"LINE={line}",
            "kafka",
            "bash",
            "-c",
            "printf '%s\\n' \"$LINE\" | /opt/kafka/bin/kafka-console-producer.sh --bootstrap-server kafka:9092"
            + $" --topic {EventNames.TopicOf(type)} --property parse.headers=true --property parse.key=true"
            + " --property 'headers.delimiter=|' --property 'key.separator=|'");
    }

    private async Task StandsEvenAsync()
    {
        var sums = await platform.ComposeAsync(
            "exec", "--no-TTY", "database", "psql", "--username", "platform", "--dbname", Services.Payments, "--tuples-only", "--no-align", "--command",
            "select count(*) from (select booking_id from booking_lines group by booking_id having sum(paisa) <> 0) as uneven");
        sums.Trim().ShouldBe("0");
    }

    private static JsonElement PayoutOf(JsonElement money)
    {
        var payouts = money.GetProperty("payouts").GetProperty("items");
        payouts.GetArrayLength().ShouldBe(1);
        return payouts[0];
    }

    private static long Paisa(JsonElement answer, string name) => answer.GetProperty(name).GetInt64();

    internal static async Task<Guid> ReadIdAsync(HttpClient person) =>
        (await PlatformClient.SendAsync(person, HttpMethod.Get, "account")).GetProperty("id").GetGuid();

    private static Task<JsonElement> ReadAsync(HttpClient person, string path) =>
        PlatformClient.SendAsync(person, HttpMethod.Get, PlatformClient.InPayments(path));

    private static Task<JsonElement> PostAsync(HttpClient person, string path, object body) =>
        PlatformClient.SendAsync(person, HttpMethod.Post, PlatformClient.InPayments(path), body);

    internal static async Task<JsonElement> WaitForAsync(HttpClient person, string path, Func<JsonElement, bool> isReached)
    {
        JsonElement last = default;
        (await Eventually.IsTrueAsync(
            async () =>
            {
                using var answer = await person.GetAsync(PlatformClient.InPayments(path), Token);

                if (!answer.IsSuccessStatusCode)
                {
                    return false;
                }

                last = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(Token)).RootElement;
                return isReached(last);
            },
            Token,
            _limit)).ShouldBeTrue($"{path}: {last}");
        return last;
    }
}
