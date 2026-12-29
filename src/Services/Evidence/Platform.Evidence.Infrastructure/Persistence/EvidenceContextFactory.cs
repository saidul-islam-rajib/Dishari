using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Persistence;

public sealed class EvidenceContextFactory : IDesignTimeDbContextFactory<EvidenceContext>
{
    public EvidenceContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<EvidenceContext>();
        options.UseServiceDatabase(string.Empty);
        return new EvidenceContext(options.Options);
    }
}
