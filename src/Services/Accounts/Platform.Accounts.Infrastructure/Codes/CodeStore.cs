using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Messages;

namespace Platform.Accounts.Infrastructure.Codes;

public sealed class CodeStore(AccountsContext context) : ICodeStore, ICodeLanguages
{
    public async Task<string> FindLatestAsync(PhoneId phoneId, CancellationToken cancellationToken) =>
        await context.CodeRequests
            .Where(request => request.PhoneId == phoneId)
            .OrderByDescending(request => request.RequestedAt)
            .Select(request => request.Language)
            .FirstOrDefaultAsync(cancellationToken) ?? MessageTextFiles.DefaultLanguage;

    public Task<CodeRequest?> FindAsync(CodeRequestId id, CancellationToken cancellationToken) =>
        context.CodeRequests.SingleOrDefaultAsync(request => request.Id == id, cancellationToken);

    public Task WaitForTurnAsync(CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"codes"}, 0))", cancellationToken);

    public async Task<SentCodes> CountSentAsync(
        byte[] contactIndex,
        PhoneId phoneId,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var recent = context.CodeRequests.AsNoTracking().Where(request => request.SentAt > since);
        return new SentCodes(
            await recent
                .Where(request => request.ContactIndex == contactIndex || request.PhoneId == phoneId)
                .SumAsync(request => request.TimesSent, cancellationToken),
            await recent.SumAsync(request => request.TimesSent, cancellationToken));
    }

    public void Add(CodeRequest request) => context.CodeRequests.Add(request);
}

internal sealed class CodeRequestMapping : IEntityTypeConfiguration<CodeRequest>
{
    public void Configure(EntityTypeBuilder<CodeRequest> builder)
    {
        builder.Property(request => request.Channel).HasConversion<string>();
        builder.Property(request => request.Kind).HasConversion<string>();
        builder.Property(request => request.Purpose).HasConversion<string>();
        builder.Ignore(request => request.Contact);
        builder.HasIndex(request => new { request.ContactIndex, request.RequestedAt });
        builder.HasIndex(request => new { request.PhoneId, request.RequestedAt });
        builder.HasIndex(request => request.SentAt);
        builder.HasOne<Phone>().WithMany().HasForeignKey(request => request.PhoneId);
    }
}
