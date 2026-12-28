using System.Diagnostics;
using System.Text;

namespace Platform.RuleChecker;

public sealed class GitRepository(string folder)
{
    private const char Separator = '\0';

    public string Root => Run("rev-parse", "--show-toplevel").Trim();

    public IReadOnlyList<SourceFile> ReadTrackedFiles() =>
    [
        .. Split(Run("ls-files", "-z", "--cached", "--others", "--exclude-standard"))
            .Where(path => File.Exists(Path.Combine(folder, path)))
            .Select(path => new SourceFile(path, File.ReadAllText(Path.Combine(folder, path))))
            .Where(IsText),
    ];

    public IReadOnlyList<SourceFile> ReadStagedFiles() =>
    [
        .. Split(Run("diff", "--cached", "--name-only", "--diff-filter=ACMR", "-z"))
            .Select(path => new SourceFile(path, Run("show", $":{path}")))
            .Where(IsText),
    ];

    public IReadOnlyList<(string Commit, string Message)> ReadCommitMessages(string range) =>
    [
        .. Split(Run("log", "-z", "--format=%H%n%B", range, "--"))
            .Select(entry => entry.Split('\n', 2))
            .Select(parts => (parts[0], parts[^1])),
    ];

    public string ReadBranchName() => Run("branch", "--show-current").Trim();

    public string? ReadSetting(string name)
    {
        var (exitCode, output, _) = Execute("config", "--get", name);
        return exitCode == 0 ? output.Trim() : null;
    }

    private static bool IsText(SourceFile file) => !file.Content.Contains(Separator, StringComparison.Ordinal);

    private static string[] Split(string output) => output.Split(Separator, StringSplitOptions.RemoveEmptyEntries);

    private string Run(params string[] arguments)
    {
        var (exitCode, output, error) = Execute(arguments);
        return exitCode == 0 ? output : throw new InvalidOperationException(error.Trim());
    }

    private (int ExitCode, string Output, string Error) Execute(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        })!;

        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error.GetAwaiter().GetResult());
    }
}
