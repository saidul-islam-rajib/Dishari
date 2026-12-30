using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Platform.Persistence;

namespace Platform.Talk.Infrastructure.Persistence;

public sealed class TalkContextFactory : IDesignTimeDbContextFactory<TalkContext>
{
    public TalkContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TalkContext>();
        options.UseServiceDatabase(string.Empty);
        return new TalkContext(options.Options);
    }
}
