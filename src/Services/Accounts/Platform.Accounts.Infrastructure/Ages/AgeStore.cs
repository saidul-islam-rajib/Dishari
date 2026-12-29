using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Ages;
using Platform.Accounts.Infrastructure.Cleaning;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Accounts.Infrastructure.Ages;

public sealed class CalendarOptions : IValidatableObject
{
    public const string Section = "Calendar";

    [Required]
    public string? TimeZone { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone!, out _))
        {
            yield return new ValidationResult($"The time zone {TimeZone} doesn't exist.", [nameof(TimeZone)]);
        }
    }
}

internal static class AgeRegistration
{
    public static void AddAges(this IHostApplicationBuilder builder)
    {
        builder.Services.AddValidated<CalendarOptions>(builder.Configuration, CalendarOptions.Section);
        builder.Services.AddSingleton(services => new LocalCalendar(
            TimeZoneInfo.FindSystemTimeZoneById(services.GetRequiredService<CalendarOptions>().TimeZone!)));
        builder.Services.AddScoped<IAgeStore, AgeStore>();
        builder.Services.AddScoped<ICleaner, AgeCleaner>();
    }
}

internal sealed class AgeStore(AccountsContext context) : IAgeStore
{
    public Task<AccountAge?> FindAsync(AccountId id, CancellationToken cancellationToken) =>
        context.AccountAges.SingleOrDefaultAsync(age => age.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AccountAge>> ListChildrenAsync(byte[] guardianIndex, CancellationToken cancellationToken) =>
        await context.AccountAges
            .Where(age => age.GuardianIndex == guardianIndex)
            .OrderBy(age => age.GuardianAgreedAt)
            .ToListAsync(cancellationToken);

    public void Add(AccountAge age) => context.AccountAges.Add(age);
}

internal sealed class AgeCleaner(AccountsContext context, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await context.AccountAges.Where(age => age.AdultAt <= now).ExecuteUpdateAsync(
            change => change
                .SetProperty(age => age.AdultAt, (DateTimeOffset?)null)
                .SetProperty(age => age.GuardianContent, (byte[]?)null)
                .SetProperty(age => age.GuardianIndex, (byte[]?)null)
                .SetProperty(age => age.GuardianAgreedAt, (DateTimeOffset?)null),
            cancellationToken);
    }
}

internal sealed class AgePart(AccountsContext context, IAccountStore accounts, GuardianNumbers guardians) : IPersonalPart
{
    public string Name => "age";

    public Type Entity => typeof(AccountAge);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.AccountAges
            .Where(age => age.Id == accountId)
            .Select(age => new { age.StatedAt, age.AdultAt, age.GuardianAgreedAt })
            .ToListAsync(cancellationToken);

    public async Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(accountId, cancellationToken) is { } account)
        {
            await guardians.ReleaseAsync(account, cancellationToken);
        }

        await context.AccountAges.Where(age => age.Id == accountId).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class AccountAgeMapping : IEntityTypeConfiguration<AccountAge>
{
    public void Configure(EntityTypeBuilder<AccountAge> builder)
    {
        builder.HasIndex(age => age.GuardianIndex);
        builder.HasIndex(age => age.AdultAt);
        builder.HasOne<Account>().WithOne().HasForeignKey<AccountAge>(age => age.Id);
    }
}
