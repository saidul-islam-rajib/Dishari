using System.Diagnostics;

namespace Platform.Testing;

public static class Eventually
{
    private static readonly TimeSpan _defaultLimit = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan _pause = TimeSpan.FromMilliseconds(100);

    public static async Task<bool> IsTrueAsync(
        Func<Task<bool>> condition,
        CancellationToken cancellationToken,
        TimeSpan? limit = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var watch = Stopwatch.StartNew();

        while (!await condition())
        {
            if (watch.Elapsed > (limit ?? _defaultLimit))
            {
                return false;
            }

            await Task.Delay(_pause, cancellationToken);
        }

        return true;
    }
}
