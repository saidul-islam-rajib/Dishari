using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Identity.Infrastructure.Papers;

internal sealed class PaperCleaner(IdentityContext context, ISettings settings, LocalCalendar calendar, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var refused = now.AddDays(-values.WholeNumber(IdentitySettings.RefusedDays));
        var ended = clock.GetDate(calendar.Zone).AddDays(-values.WholeNumber(IdentitySettings.EndedDays));
        var loose = now.AddDays(-1);

        await RemoveAsync(
            paper => (paper.State == PaperState.Refused || paper.State == PaperState.Replaced) && paper.EndedAt < refused,
            cancellationToken);
        await RemoveAsync(paper => paper.State == PaperState.Accepted && paper.LastDay < ended, cancellationToken);
        await context.PaperPictures.Where(picture => picture.PaperId == null && !picture.IsForWork && picture.KeptAt < loose)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task RemoveAsync(Expression<Func<Paper, bool>> which, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var papers = context.Papers.Where(which);
        await context.PaperPictures.Where(picture => papers.Any(paper => paper.Id == picture.PaperId))
            .ExecuteDeleteAsync(cancellationToken);
        await papers.ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
