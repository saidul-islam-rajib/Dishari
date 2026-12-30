using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Platform.Persistence;

public static class OwnConnections
{
    public static void UseOwnConnections(this DbContext context, string purpose, int most)
    {
        ArgumentNullException.ThrowIfNull(context);
        var known = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString());
        known.ApplicationName = $"{known.ApplicationName ?? known.Database} {purpose}";
        known.MinPoolSize = 0;
        known.MaxPoolSize = most;
        context.Database.SetConnectionString(known.ConnectionString);
    }
}
