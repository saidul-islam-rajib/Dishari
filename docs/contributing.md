# Contributing

## Set up a clone

Install the .NET 10 SDK, then run once in each clone:

```sh
git config core.hooksPath .githooks
git config platform.bannedwords "word,another word"
```

The first line turns on the checks before each commit. The second holds the words that must never appear in the repository. It stays outside the repository, because writing the list here would break the rule. GitHub reads the same list from the repository variable `PLATFORM_BANNED_WORDS`.

## Everyday commands

| Need | Command |
| --- | --- |
| Build everything | `dotnet build` |
| Run every server test | `dotnet test` |
| Check the format | `dotnet format --verify-no-changes` |
| Check the repository rules | `dotnet run --project tools/Platform.RuleChecker -- all` |

## Repository rules

The rule checker reads [config/rules.json](../config/rules.json) and refuses:

- comments in code
- markers for unfinished work
- banned words in names, text, branches and commit messages
- passwords, keys and tokens
- web and IP addresses fixed in code
- credit lines in commit messages

An exception needs the files, the rule and a reason in the same file.

Every change comes with tests for the normal case and the corner cases.
