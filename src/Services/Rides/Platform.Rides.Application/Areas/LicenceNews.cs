using Platform.Application;
using Platform.Rides.Domain.Areas;

namespace Platform.Rides.Application.Areas;

public sealed class LicenceNews(IAreaStore areas)
{
    public async Task LearnAsync(string service, bool isOpen, DateOnly? goodUntil, int version, CancellationToken cancellationToken)
    {
        if (service != RideDoor.Service)
        {
            return;
        }

        var known = await areas.FindLicenceAsync(service, cancellationToken);

        if (known is null)
        {
            known = new KnownLicence(new KnownLicenceId(Guid.CreateVersion7()), service);
            areas.Add(known);
        }

        known.Learn(isOpen, goodUntil, version);
    }
}
