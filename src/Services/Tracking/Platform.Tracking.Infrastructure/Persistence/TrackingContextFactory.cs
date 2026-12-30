using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Platform.Persistence;

namespace Platform.Tracking.Infrastructure.Persistence;

public sealed class TrackingContextFactory : IDesignTimeDbContextFactory<TrackingContext>
{
    public TrackingContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TrackingContext>();
        options.UseServiceDatabase(string.Empty);
        return new TrackingContext(options.Options);
    }
}
