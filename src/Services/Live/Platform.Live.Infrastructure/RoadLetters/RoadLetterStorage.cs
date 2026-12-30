using Microsoft.EntityFrameworkCore;
using Platform.Live.Application.RoadLetters;
using Platform.Live.Domain.RoadLetters;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.RoadLetters;

internal sealed class RoadLetterStore(LiveContext context) : IRoadLetterStore
{
    public Task<RoadLetter?> FindAsync(RoadLetterId id, CancellationToken cancellationToken) =>
        context.RoadLetters.AsNoTracking().SingleOrDefaultAsync(letter => letter.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RoadLetter>> ListAsync(Guid? after, int size, CancellationToken cancellationToken)
    {
        var found = context.RoadLetters.AsNoTracking();

        if (after is { } id && await FindAsync(new RoadLetterId(id), cancellationToken) is { } last)
        {
            found = found.Where(letter => letter.SentAt < last.SentAt);
        }

        return await found.OrderByDescending(letter => letter.SentAt).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoadLetter>> ListAboutAsync(
        IReadOnlyCollection<Guid> holes, CancellationToken cancellationToken) =>
        await context.RoadLetters.AsNoTracking()
            .Where(letter => letter.Holes.Any(hole => holes.Contains(hole)))
            .ToListAsync(cancellationToken);

    public void Add(RoadLetter letter) => context.RoadLetters.Add(letter);
}
