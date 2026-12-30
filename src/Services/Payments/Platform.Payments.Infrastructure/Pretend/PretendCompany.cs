using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Pretend;

public sealed class CompanyOptions
{
    public const string Section = "Company";

    public bool Pretend { get; set; }

    public Uri? PretendPage { get; set; }

    [Required]
    public string RefusedEnding { get; set; } = string.Empty;

    [Required]
    public string SilentEnding { get; set; } = string.Empty;

    [Range(0, 10_000)]
    public int ChargePerTenThousand { get; set; }

    [Required]
    public string LostEnding { get; set; } = string.Empty;
}

public enum PretendDeed
{
    Pay,
    PayLess,
    Wait,
    Refuse,
}

public sealed class PretendPayment
{
    public Guid Number { get; init; }

    public bool IsIn { get; init; }

    public long Paisa { get; set; }

    public long Asked { get; init; }

    public string Way { get; init; } = string.Empty;

    public CompanyAnswer Answer { get; set; }

    public string CompanyNumber { get; init; } = string.Empty;

    public string? CardCode { get; set; }

    public bool KeepsCard { get; init; }

    public DateTimeOffset MadeAt { get; init; }

    public DateTimeOffset? AnsweredAt { get; set; }
}

public interface IPretendCompany
{
    Task<PretendPayment?> FindAsync(Guid number, CancellationToken cancellationToken);

    Task<bool> PlayAsync(Guid number, PretendDeed deed, CancellationToken cancellationToken);
}

internal sealed partial class PretendCompany(
    IServiceScopeFactory scopes, CompanyOptions options, LocalCalendar calendar, TimeProvider clock)
    : IPaymentCompany, IPretendCompany
{
    private const string CardDigits = "4242";
    private const string SettlementDay = "yyyyMMdd";
    private const int Whole = 10_000;

    public bool IsOpen => true;

    public Task<Uri?> StartAsync(MoneyIn money, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(money);
        return UseAsync(
            async context =>
            {
                if (!await context.PretendPayments.AnyAsync(payment => payment.Number == money.Number, cancellationToken))
                {
                    var isSaved = money.SavedCard is not null;
                    context.PretendPayments.Add(new PretendPayment
                    {
                        Number = money.Number,
                        IsIn = true,
                        Asked = money.Paisa,
                        Paisa = isSaved ? money.Paisa : 0,
                        Way = money.Way,
                        KeepsCard = money.KeepsCard,
                        CardCode = money.SavedCard,
                        Answer = isSaved ? CompanyAnswer.Paid : CompanyAnswer.Started,
                        CompanyNumber = NameOf(money.Number),
                        MadeAt = clock.GetUtcNow(),
                        AnsweredAt = isSaved ? clock.GetUtcNow() : null,
                    });
                    await context.SaveChangesAsync(cancellationToken);
                }

                return money.SavedCard is null ? new Uri(options.PretendPage!, money.Number.ToString()) : null;
            });
    }

    public Task SendAsync(MoneyOut money, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(money);
        return UseAsync(
            async context =>
            {
                if (await context.PretendPayments.AnyAsync(payment => payment.Number == money.Number, cancellationToken))
                {
                    return false;
                }

                var number = money.Receiver?.Number ?? string.Empty;

                if (number.EndsWith(options.LostEnding, StringComparison.Ordinal))
                {
                    throw new TimeoutException();
                }

                var answer = number.EndsWith(options.RefusedEnding, StringComparison.Ordinal)
                    ? CompanyAnswer.Refused
                    : number.EndsWith(options.SilentEnding, StringComparison.Ordinal) ? CompanyAnswer.Waiting : CompanyAnswer.Paid;
                context.PretendPayments.Add(new PretendPayment
                {
                    Number = money.Number,
                    Asked = money.Paisa,
                    Paisa = answer == CompanyAnswer.Paid ? money.Paisa : 0,
                    Way = money.Receiver?.Way ?? string.Empty,
                    Answer = answer,
                    CompanyNumber = NameOf(money.Number),
                    MadeAt = clock.GetUtcNow(),
                    AnsweredAt = answer == CompanyAnswer.Waiting ? null : clock.GetUtcNow(),
                });
                await context.SaveChangesAsync(cancellationToken);
                return true;
            });
    }

    public Task ForgetCardAsync(string code, CancellationToken cancellationToken) => UseAsync(context =>
        context.PretendPayments.Where(payment => payment.CardCode == code)
            .ExecuteUpdateAsync(payment => payment.SetProperty(change => change.CardCode, (string?)null), cancellationToken));

    public Task<IReadOnlyList<CompanyEntry>> ListAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) => UseAsync<IReadOnlyList<CompanyEntry>>(
        async context => await context.PretendPayments
            .Where(payment => payment.Answer == CompanyAnswer.Paid && payment.AnsweredAt >= from && payment.AnsweredAt < to)
            .Select(payment => new CompanyEntry(payment.Number, payment.IsIn ? payment.Paisa : -payment.Paisa))
            .ToListAsync(cancellationToken));

    public async Task<IReadOnlyList<CompanySettlement>> ListSettlementsAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        List<CompanySettlement> settlements = [];

        for (var day = calendar.DayOf(from); calendar.StartOf(day) < to; day = day.AddDays(1))
        {
            if (await SettleAsync(day, cancellationToken) is { } settlement)
            {
                settlements.Add(settlement);
            }
        }

        return settlements;
    }

    public async Task<CompanySettlement?> FindSettlementAsync(string text, CancellationToken cancellationToken) =>
        SettlementNumber().Match(text) is { Success: true } found
        && DateOnly.TryParseExact(found.Groups[1].ValueSpan, SettlementDay, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? await SettleAsync(day, cancellationToken)
            : null;

    public async Task<CompanyWord> AskAsync(Guid number, CancellationToken cancellationToken) =>
        await FindAsync(number, cancellationToken) is { } payment
            ? new CompanyWord(
                payment.Answer,
                payment.Paisa,
                payment.Answer is CompanyAnswer.Paid or CompanyAnswer.Refused ? payment.CompanyNumber : null,
                payment.CardCode is { } code ? new CompanyCard(code, CardDigits) : null)
            : new CompanyWord(CompanyAnswer.Unknown);

    public Task<PretendPayment?> FindAsync(Guid number, CancellationToken cancellationToken) => UseAsync(context =>
        context.PretendPayments.AsNoTracking().SingleOrDefaultAsync(payment => payment.Number == number, cancellationToken));

    public Task<bool> PlayAsync(Guid number, PretendDeed deed, CancellationToken cancellationToken) => UseAsync(
        async context =>
        {
            if (await context.PretendPayments.FindAsync([number], cancellationToken) is not { } payment
                || payment.Answer is CompanyAnswer.Paid or CompanyAnswer.Refused)
            {
                return false;
            }

            payment.Answer = deed switch
            {
                PretendDeed.Refuse => CompanyAnswer.Refused,
                PretendDeed.Wait => CompanyAnswer.Waiting,
                _ => CompanyAnswer.Paid,
            };
            payment.Paisa = deed switch
            {
                PretendDeed.Pay => payment.Asked,
                PretendDeed.PayLess => payment.Asked - 1,
                _ => 0,
            };
            payment.CardCode = payment.KeepsCard && payment.Answer == CompanyAnswer.Paid ? $"card-{number:N}" : payment.CardCode;
            payment.AnsweredAt = clock.GetUtcNow();
            await context.SaveChangesAsync(cancellationToken);
            return true;
        });

    [GeneratedRegex(@"PRETEND-(\d{8})", RegexOptions.CultureInvariant)]
    private static partial Regex SettlementNumber();

    private async Task<CompanySettlement?> SettleAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var entries = await ListAsync(calendar.StartOf(day), calendar.StartOf(day.AddDays(1)), cancellationToken);
        var comes = entries.Where(entry => entry.Paisa > 0).Sum(entry => entry.Paisa);
        return entries.Count == 0
            ? null
            : new CompanySettlement(
                $"PRETEND-{day.ToString(SettlementDay, CultureInfo.InvariantCulture)}",
                entries.Sum(entry => entry.Paisa),
                comes * options.ChargePerTenThousand / Whole);
    }

    private static string NameOf(Guid number) =>
        string.Create(CultureInfo.InvariantCulture, $"P{number:N}").ToUpperInvariant();

    private async Task<T> UseAsync<T>(Func<PaymentsContext, Task<T>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<PaymentsContext>());
    }
}

internal sealed class NoPaymentCompany : IPaymentCompany
{
    public bool IsOpen => false;

    public Task<Uri?> StartAsync(MoneyIn money, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No payment company is connected.");

    public Task SendAsync(MoneyOut money, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No payment company is connected.");

    public Task ForgetCardAsync(string code, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No payment company is connected.");

    public Task<IReadOnlyList<CompanyEntry>> ListAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No payment company is connected.");

    public Task<IReadOnlyList<CompanySettlement>> ListSettlementsAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No payment company is connected.");

    public Task<CompanySettlement?> FindSettlementAsync(string text, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No payment company is connected.");

    public Task<CompanyWord> AskAsync(Guid number, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No payment company is connected.");
}

internal sealed class PretendPaymentMapping : IEntityTypeConfiguration<PretendPayment>
{
    public void Configure(EntityTypeBuilder<PretendPayment> builder)
    {
        builder.HasKey(payment => payment.Number);
        builder.Property(payment => payment.Number).ValueGeneratedNever();
        builder.Property(payment => payment.Answer).HasConversion<string>();
        builder.HasIndex(payment => payment.CompanyNumber).IsUnique();
    }
}
