using System.Text;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Infrastructure.Accounts;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Accounts.Tests.Running;
using Platform.Evidence.Contracts.Events;

namespace Platform.Accounts.Tests.PersonalParts;

public sealed class BlockedNumberTests(Containers containers)
{
    private static readonly TimeSpan _arrives = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _quiet = TimeSpan.FromSeconds(3);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_account_with_a_blocked_number_is_told()
    {
        await using var app = new AccountsApp(containers);
        var rider = await app.SignUpAsync();
        await app.BlockAsync(rider.Account);
        await app.BlockAsync(rider.Account);

        var again = await SignUpAgainAsync(app, rider.Number);
        again.ShouldNotBe(rider.Account);
        ReadUsed(app, again).ShouldHaveSingleItem().ShouldContain(rider.Account.ToString());

        await app.BlockAsync(again);
        var third = await SignUpAgainAsync(app, rider.Number);
        ReadUsed(app, third).ShouldHaveSingleItem().ShouldContain(again.ToString());
    }

    [Fact]
    public async Task A_lifted_block_and_a_free_number_tell_nothing()
    {
        await using var app = new AccountsApp(containers);
        var rider = await app.SignUpAsync();
        await app.BlockAsync(rider.Account);
        await app.BlockAsync(rider.Account, blocked: false);
        await app.BlockAsync(Guid.NewGuid());
        (await app.ReadAsync(context => context.BlockedNumbers.CountAsync(Token))).ShouldBe(0);
        ReadUsed(app, await SignUpAgainAsync(app, rider.Number), _quiet).ShouldBeEmpty();
    }

    private static async Task<Guid> SignUpAgainAsync(AccountsApp app, string number)
    {
        var guest = await Guest.CreateAsync(app);
        return (await (await guest.SignUpAsync(number, "Karim", notMine: true)).ReadTokensAsync()).Account;
    }

    private static List<string> ReadUsed(AccountsApp app, Guid account, TimeSpan? patience = null)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = app.Kafka,
            GroupId = Guid.NewGuid().ToString(),
            AutoOffsetReset = AutoOffsetReset.Earliest,
        }).Build();
        consumer.Subscribe("accounts.events");
        var found = new List<string>();

        while (consumer.Consume(found.Count == 0 ? patience ?? _arrives : _quiet) is { Message: var message })
        {
            var name = Encoding.UTF8.GetString(message.Headers.GetLastBytes("message-type"));

            if (name.EndsWith("BlockedNumberUsed", StringComparison.Ordinal)
                && message.Value.Contains(account.ToString(), StringComparison.Ordinal))
            {
                found.Add(message.Value);
            }
        }

        return found;
    }
}

internal static class Blocks
{
    public static Task BlockAsync(this AccountsApp app, Guid account, bool blocked = true) => app.UseAsync(async services =>
    {
        await new RiderBlockConsumer(services.GetRequiredService<AccountsContext>())
            .HandleAsync(new RiderBlockChanged(account, blocked), TestContext.Current.CancellationToken);
        return true;
    });
}
