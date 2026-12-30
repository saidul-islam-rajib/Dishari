using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Domain.Transfers;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Infrastructure.Transfers;
using Platform.Payments.Tests.Company;
using Platform.Payments.Tests.Running;

namespace Platform.Payments.Tests.Transfers;

public sealed class TransferTests(Containers containers)
{
    private static readonly DateTimeOffset _now = new(2026, 12, 30, 6, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Money_needs_an_amount_and_one_way_to_go()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Make(paisa: 0));
        Should.Throw<ArgumentOutOfRangeException>(() => Make(paisa: -5));
        Should.Throw<ArgumentException>(() => Make(hasReceiver: false));
        Should.Throw<ArgumentException>(() => Make(paysBack: "P1"));
    }

    [Fact]
    public void The_first_answer_counts_and_the_receiver_is_forgotten()
    {
        var transfer = Make();

        transfer.Try(_now.AddMinutes(1));
        transfer.End(true, "P1", _now);
        transfer.End(false, "P2", _now.AddDays(1));
        transfer.Try(_now.AddDays(1));

        (transfer.State, transfer.CompanyNumber, transfer.Tries, transfer.EndedAt).ShouldBe((TransferState.Sent, "P1", 1, _now));
        transfer.Receiver.ShouldBeNull();
        transfer.NextAt.ShouldBeNull();
        transfer.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<TransferEnded>().IsSent.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 60)]
    [InlineData(3, 240)]
    [InlineData(7, 3600)]
    [InlineData(5000, 3600)]
    public async Task Pauses_grow_up_to_a_limit(int tries, int seconds)
    {
        await using var app = new PaymentsApp(containers);

        app.Services.GetRequiredService<IPauses>().After(tries).ShouldBe(TimeSpan.FromSeconds(seconds));
    }

    [Fact]
    public async Task Several_copies_at_once_send_the_money_once()
    {
        await using var app = new PaymentsApp(containers);
        using var first = CompanyAccountTests.Team(app);
        using var second = CompanyAccountTests.Team(app);
        await app.OpenCompanyAsync(first, second);
        await app.UseAsync(async services =>
        {
            services.GetRequiredService<TransferDesk>().PayBack(Guid.NewGuid(), 500, "PAID");
            await services.GetRequiredService<PaymentsContext>().SaveChangesAsync(Token);
            return true;
        });

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => app.SendMoneyAsync()));

        var (sent, reached) = await app.UseAsync(async services =>
        {
            var context = services.GetRequiredService<PaymentsContext>();
            return (
                await context.Set<Transfer>().AsNoTracking().SingleAsync(transfer => transfer.Kind == TransferKind.Refund, Token),
                await context.Set<PretendPayment>().CountAsync(payment => payment.Asked == 500, Token));
        });
        (sent.State, sent.Tries, reached).ShouldBe((TransferState.Sent, 1, 1));
    }

    private static Transfer Make(long paisa = 100, bool hasReceiver = true, string? paysBack = null) => new(
        new TransferId(Guid.NewGuid()), TransferKind.Payout, Guid.NewGuid(), paisa, hasReceiver ? [1] : null, paysBack, _now);
}
