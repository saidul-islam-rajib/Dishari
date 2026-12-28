using Platform.RuleChecker;

return new CheckerCommand(
    new GitRepository(Directory.GetCurrentDirectory()),
    Environment.GetEnvironmentVariable,
    Console.Out).Run(args);
