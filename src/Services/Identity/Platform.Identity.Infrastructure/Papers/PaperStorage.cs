using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Identity.Application.Papers;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Identity.Infrastructure.Papers;

internal sealed class PaperStore(IdentityContext context) : IPaperStore
{
    public async Task<IReadOnlyList<Paper>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.Papers.Where(paper => paper.AccountId == accountId).OrderBy(paper => paper.GivenAt).ToListAsync(cancellationToken);

    public Task<Paper?> FindAsync(PaperId id, CancellationToken cancellationToken) =>
        context.Papers.SingleOrDefaultAsync(paper => paper.Id == id, cancellationToken);

    public Task<bool> IsAcceptedElsewhereAsync(
        string kind, byte[] numberIndex, Guid accountId, CancellationToken cancellationToken) =>
        context.Papers.AnyAsync(
            paper => paper.Kind == kind
                && paper.NumberIndex == numberIndex
                && paper.State == PaperState.Accepted
                && paper.AccountId != accountId,
            cancellationToken);

    public Task<PaperPicture?> FindPictureAsync(PaperPictureId id, CancellationToken cancellationToken) =>
        context.PaperPictures.SingleOrDefaultAsync(picture => picture.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Guid>> ListAcceptedPicturesAsync(
        string kind, IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken) =>
        (await context.Papers.AsNoTracking()
            .Where(paper => paper.Kind == kind && paper.State == PaperState.Accepted && accounts.Contains(paper.AccountId))
            .ToListAsync(cancellationToken))
            .ToDictionary(paper => paper.AccountId, paper => paper.Pictures[0].Picture);

    public Task<int> CountPicturesAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.PaperPictures.CountAsync(picture => picture.AccountId == accountId && picture.KeptAt > since, cancellationToken);

    public async Task RemoveOfVehicleAsync(VehicleId vehicle, CancellationToken cancellationToken)
    {
        var papers = context.Papers.Where(paper => paper.VehicleId == vehicle);
        await context.PaperPictures.Where(picture => papers.Any(paper => paper.Id == picture.PaperId))
            .ExecuteDeleteAsync(cancellationToken);
        await papers.ExecuteDeleteAsync(cancellationToken);
    }

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.PaperPictures.Where(picture => picture.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.Papers.Where(paper => paper.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.Papers.Where(paper => paper.DecidedBy == accountId)
            .ExecuteUpdateAsync(paper => paper.SetProperty(entity => entity.DecidedBy, (Guid?)null), cancellationToken);
    }

    public void Add(Paper paper) => context.Papers.Add(paper);

    public void Add(PaperPicture picture) => context.PaperPictures.Add(picture);
}

internal sealed class PaperMapping : IEntityTypeConfiguration<Paper>
{
    public void Configure(EntityTypeBuilder<Paper> builder)
    {
        builder.Property(paper => paper.State).HasConversion<string>();
        builder.Property(paper => paper.Pictures).HasJson();
        builder.Ignore(paper => paper.Refusal);
        builder.HasIndex(paper => new { paper.AccountId, paper.Kind });
        builder.HasIndex(paper => new { paper.Kind, paper.NumberIndex });
        builder.HasIndex(paper => new { paper.Kind, paper.HeldNumber }).IsUnique();
        builder.HasIndex(paper => new { paper.State, paper.GivenAt });
        builder.HasIndex(paper => paper.VehicleId);
    }
}

internal sealed class PaperPictureMapping : IEntityTypeConfiguration<PaperPicture>
{
    public void Configure(EntityTypeBuilder<PaperPicture> builder)
    {
        builder.HasIndex(picture => new { picture.AccountId, picture.KeptAt });
        builder.HasIndex(picture => picture.PaperId);
    }
}
