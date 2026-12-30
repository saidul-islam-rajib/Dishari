using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Platform.Persistence;

namespace Platform.Support.Infrastructure.Persistence;

public sealed class SupportContextFactory : IDesignTimeDbContextFactory<SupportContext>
{
    public SupportContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SupportContext>();
        options.UseServiceDatabase(string.Empty);
        return new SupportContext(options.Options);
    }
}
