using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Platform.Persistence;

namespace Platform.Rides.Infrastructure.Persistence;

public sealed class RidesContextFactory : IDesignTimeDbContextFactory<RidesContext>
{
    public RidesContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RidesContext>();
        options.UseServiceDatabase(string.Empty);
        return new RidesContext(options.Options);
    }
}
