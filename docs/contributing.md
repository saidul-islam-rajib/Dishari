# Contributing

## Set up a clone

Install the .NET 10 SDK, and [uv](https://docs.astral.sh/uv/) for the Python service. Then run once in each clone:

```sh
git config core.hooksPath .githooks
git config platform.bannedwords "word,another word"
```

The first line turns on the checks before each commit. The second holds the words that must never appear in the repository. It stays outside the repository, because writing the list here would break the rule. GitHub reads the same list from the repository variable `PLATFORM_BANNED_WORDS`.

## Everyday commands

| Need | Command |
| --- | --- |
| Build everything | `dotnet build` |
| Run everything locally | `dotnet run --project src/AppHost` |
| Run every server test with coverage | `tools/test.sh` |
| Run every test of the Python service | `tools/test-vision.sh` |
| Run every test of the training tool | `tools/test-training.sh` |
| Build every container image | `tools/images.sh` |
| Add a database change | `tools/add-migration.sh Accounts NameOfChange` |
| Check the format | `dotnet format --verify-no-changes` |
| Check the whole system in containers, after `tools/images.sh` | `tools/check-deploy.sh` |
| Check the repository rules | `dotnet run --project tools/Platform.RuleChecker -- all` |

## Running locally

Docker must be running. One command builds every service from the files on disk, starts the database and Kafka, and prints the address of the local control page. The gateway answers on the port in [appsettings.json](../src/AppHost/appsettings.json).

Each service reports the exact source it was built from at `/version`. If a service answers with older code, the run stops and says so. If the gateway port is busy, the run says which port to free.

Behind a company proxy with its own certificate, give its file with `--Local:ExtraCertificates` for a local run, or `EXTRA_CERTIFICATES` for `tools/images.sh`.

## Phone apps

The apps are in [mobile](../mobile). Android needs JDK 21 and the Android SDK, and iPhone needs a Mac with Xcode 26 and XcodeGen.

| Task | Command, in `mobile` |
| --- | --- |
| Tests, lint and format | `./gradlew checkFormat :androidApp:lintDebug :androidApp:testDebugUnitTest :shared:koverVerify` |
| Put the Android app on a phone | `./gradlew :androidApp:installDebug` |
| Let the Android phone reach the local server | `adb reverse tcp:8080 tcp:8080` |
| Create the iPhone project | `iosApp/generate.sh` |

`SERVER_ADDRESS` builds an app for another server, which must use https. `GOOGLE_MAPS_ANDROID_KEY` and `GOOGLE_MAPS_IOS_KEY` give the apps their Google Maps keys. Without a key, the apps show the test map. Never put a key in the repository.

Everything the apps may ask the phone for is in [phone-access.json](../config/phone-access.json). A library that asks for more fails the check. An Android app in the store asks to send SMS only when it is built with `EMERGENCY_SMS=true`, and that waits for Google's approval. Until then it opens a ready message. Test builds always ask.

## Settings

Each service lists its settings in [config/settings](../config/settings) with a type, a safe default, limits, an audience and texts. A setting that breaks its own limits stops the service from starting. After that, admins change the value on the dashboard, and the code reads it from there.

## Checks on GitHub

Every push checks rules and format, the server, the Python service, the dashboard, both phone apps and the container images. A failing test, a broken rule, or line coverage under the number in [config/test-limits.json](../config/test-limits.json) blocks the check.

## Branches

Each step has its own branch, such as `feature/hole-map`. Its commits are pushed ten at a time. When every check on GitHub has passed, the branch is merged into `main` with a merge commit.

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
