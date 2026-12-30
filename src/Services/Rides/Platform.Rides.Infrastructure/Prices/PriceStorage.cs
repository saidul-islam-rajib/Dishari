using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Persistence;
using Platform.Rides.Application.Prices;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.Prices;

public sealed class QuoteOptions
{
    public const string Section = "Quotes";

    [Required]
    public TimeSpan? KeptFor { get; set; }
}

internal sealed class QuoteCleaner(RidesContext context, QuoteOptions options, TimeProvider clock) : ICleaner
{
    public Task CleanAsync(CancellationToken cancellationToken)
    {
        var old = clock.GetUtcNow() - options.KeptFor!.Value;
        return context.Quotes.Where(quote => quote.ValidUntil < old).ExecuteDeleteAsync(cancellationToken);
    }
}

public sealed class PriceStore(RidesContext context) : IPriceStore
{
    public async Task<IReadOnlyList<PriceRule>> ListAsync(CancellationToken cancellationToken) =>
        await context.PriceRules.AsNoTracking().OrderBy(rule => rule.AreaId).ThenBy(rule => rule.Kind).ToListAsync(cancellationToken);

    public Task<PriceRule?> FindAsync(RideAreaId areaId, string kind, CancellationToken cancellationToken) =>
        context.PriceRules.SingleOrDefaultAsync(rule => rule.AreaId == areaId && rule.Kind == kind, cancellationToken);

    public async Task<IReadOnlyList<FixedPrice>> ListFixedAsync(CancellationToken cancellationToken) =>
        await context.FixedPrices.AsNoTracking().OrderBy(price => price.Name).ThenBy(price => price.Id).ToListAsync(cancellationToken);

    public Task<FixedPrice?> FindFixedAsync(FixedPriceId id, CancellationToken cancellationToken) =>
        context.FixedPrices.SingleOrDefaultAsync(price => price.Id == id, cancellationToken);

    public void Add(PriceRule rule) => context.PriceRules.Add(rule);

    public void Add(FixedPrice price) => context.FixedPrices.Add(price);

    public void Remove(FixedPrice price) => context.FixedPrices.Remove(price);
}

public sealed class QuoteStore(RidesContext context) : IQuoteStore
{
    public Task LockAsync(Guid accountId, CancellationToken cancellationToken) => context.LockAsync(accountId, cancellationToken);

    public Task<Quote?> FindAsync(QuoteId id, CancellationToken cancellationToken) =>
        context.Quotes.SingleOrDefaultAsync(quote => quote.Id == id, cancellationToken);

    public Task<int> CountAsync(Guid accountId, DateTimeOffset after, CancellationToken cancellationToken) =>
        context.Quotes.CountAsync(quote => quote.AccountId == accountId && quote.MadeAt > after, cancellationToken);

    public void Add(Quote quote) => context.Quotes.Add(quote);

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Quotes.Where(quote => quote.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}

internal sealed class PriceRuleMapping : IEntityTypeConfiguration<PriceRule>
{
    public void Configure(EntityTypeBuilder<PriceRule> builder)
    {
        builder.HasIndex(rule => new { rule.AreaId, rule.Kind }).IsUnique();
        builder.HasOne<RideArea>().WithMany().HasForeignKey(rule => rule.AreaId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(rule => rule.Details).HasJson();
        builder.Property(rule => rule.Busy!).HasJson().IsRequired(false);
        builder.Property(rule => rule.Version).IsConcurrencyToken();
    }
}

internal sealed class FixedPriceMapping : IEntityTypeConfiguration<FixedPrice>
{
    public void Configure(EntityTypeBuilder<FixedPrice> builder)
    {
        builder.Property(price => price.Area).HasJson();
        builder.Property(price => price.Special).HasJson();
        builder.Property(price => price.Version).IsConcurrencyToken();
    }
}

internal sealed class QuoteMapping : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.Property(quote => quote.Content).HasJson();
        builder.HasIndex(quote => new { quote.AccountId, quote.MadeAt });
        builder.HasIndex(quote => quote.ValidUntil);
    }
}
