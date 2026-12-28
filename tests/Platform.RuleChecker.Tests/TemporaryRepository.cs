using System.Diagnostics;

namespace Platform.RuleChecker.Tests;

internal sealed class TemporaryRepository : IDisposable
{
    public TemporaryRepository()
    {
        Directory.CreateDirectory(Folder);
        Git("init", "--quiet", "--initial-branch=main");
        Git("config", "user.name", "Test");
        Git("config", "user.email", "test@example.com");
        Git("config", "commit.gpgsign", "false");
        Write("config/rules.json", SampleRules.RulesJson);
        Git("add", ".");
        Git("commit", "--quiet", "--message", "Start");
    }

    public string Folder { get; } = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public void Write(string path, string content)
    {
        var target = Path.Combine(Folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, content);
    }

    public void Git(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = Folder })!;
        process.WaitForExit();
        process.ExitCode.ShouldBe(0);
    }

    public (int ExitCode, string Output) Check(string? bannedWords, params string[] arguments)
    {
        using var output = new StringWriter();
        var exitCode = new CheckerCommand(new GitRepository(Folder), _ => bannedWords, output).Run(arguments);
        return (exitCode, output.ToString());
    }

    public void Dispose() => Directory.Delete(Folder, recursive: true);
}
