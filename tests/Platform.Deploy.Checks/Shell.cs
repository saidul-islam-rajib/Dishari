using System.Diagnostics;

namespace Platform.Deploy.Checks;

internal sealed record Finished(int ExitCode, string Output, string Problems);

internal static class Shell
{
    public static async Task<Finished> TryRunAsync(
        string program,
        IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var start = new ProcessStartInfo(program, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var (name, value) in environment ?? new Dictionary<string, string>())
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var problems = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new Finished(process.ExitCode, await output, await problems);
    }

    public static async Task<string> RunAsync(
        string program,
        IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var finished = await TryRunAsync(program, arguments, environment);
        finished.ExitCode.ShouldBe(0, finished.Output + finished.Problems);
        return finished.Output;
    }
}
