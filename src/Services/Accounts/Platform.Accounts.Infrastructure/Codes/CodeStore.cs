using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Infrastructure.Messages;
using Platform.Accounts.Infrastructure.Persistence;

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

    public Task<int> CountSinceAsync(
        byte[] contactIndex,
        PhoneId phoneId,
        DateTimeOffset since,
        CancellationToken cancellationToken) =>
        context.CodeRequests.CountAsync(
            request => (request.ContactIndex == contactIndex || request.PhoneId == phoneId) && request.RequestedAt > since,
            cancellationToken);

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
        builder.HasOne<Phone>().WithMany().HasForeignKey(request => request.PhoneId);
    }
}
