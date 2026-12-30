using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Live.Domain.Corrections;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.OwnParts;

internal sealed class LiveParts(LiveContext context) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(PlaceCorrection)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["placeCorrections"] = await context.PlaceCorrections
                .Where(correction => correction.AccountId == accountId)
                .OrderBy(correction => correction.SentAt)
                .Select(correction => new
                {
                    correction.Thing,
                    correction.Name,
                    correction.Latitude,
                    correction.Longitude,
                    correction.OtherSide,
                    correction.Note,
                    correction.SentAt,
                    correction.State,
                })
                .ToListAsync(cancellationToken),
        };
}
