using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Platform.Persistence;

namespace Platform.Live.Infrastructure.Persistence;

public sealed class LiveContextFactory : IDesignTimeDbContextFactory<LiveContext>
{
    public LiveContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LiveContext>();
        options.UseServiceDatabase(string.Empty);
        return new LiveContext(options.Options);
    }
}
