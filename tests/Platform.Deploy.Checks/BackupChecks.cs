using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed partial class BackupChecks(DeployedPlatform platform)
{
    private static readonly string[] _services = [Services.Accounts, Services.Live, Services.Evidence, Services.Support, Services.Identity, Services.Payments, Services.Rides];
    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(3);

    [Fact]
    public async Task A_copy_restores_into_an_empty_system_with_the_same_data()
    {
        var phone = Guid.NewGuid().ToString();
        using var client = new HttpClient();
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var registered = await client.PostAsJsonAsync(
            new Uri(platform.Gateway, "/api/accounts/phones"),
            new { installId = phone, secret, system = "Android", appVersion = "0.1.0" },
            TestContext.Current.CancellationToken);
        registered.EnsureSuccessStatusCode();
        var owner = await platform.OpenOwnerAsync();
        var hole = await PlatformClient.AddHoleAsync(owner.Client, 23.75, 90.4);
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Salma");
        await PlatformClient.StateAgeAsync(person);
        var upload = await PlatformClient.UploadAsync(person, RandomNumberGenerator.GetBytes(100));
        var contact = await SupportChecks.AddContactAsync(platform, owner, person);
        var rider = await IdentityChecks.OpenRiderAsync(person);
        var area = await RideChecks.AddAreaAsync(owner.Client);
        var payments = new PaymentsChecks(platform);
        var order = await payments.OpenOrderAsync(await PaymentsChecks.ReadIdAsync(person));
        await PaymentsChecks.WaitForAsync(person, $"charges/trip/{order}", _ => true);
        var expected = new Dictionary<string, string>
        {
            [Services.Accounts] = phone,
            [Services.Live] = hole.ToString(),
            [Services.Evidence] = upload.ToString(),
            [Services.Support] = contact.Id.ToString(),
            [Services.Identity] = rider.Vehicle.ToString(),
            [Services.Rides] = area.ToString(),
            [Services.Payments] = order.ToString(),
        };
        await platform.ComposeAsync(["pause", .. _services]);

        try
        {
            foreach (var (service, text) in expected)
            {
                var copy = $"same_{service}";
                await BackUpAsync(service);
                (await RestoreAsync(copy, service: service)).ExitCode.ShouldBe(0);

                var original = await DescribeAsync(service);
                original.ShouldContain(text);
                Hash(await DescribeAsync(copy)).ShouldBe(Hash(original));
            }
        }
        finally
        {
            await platform.ComposeAsync(["unpause", .. _services]);
        }
    }

    [Fact]
    public async Task A_database_with_data_is_never_written_over()
    {
        await BackUpAsync();
        var restored = await RestoreAsync("accounts");
        restored.ExitCode.ShouldNotBe(0);
        restored.Problems.ShouldContain("already holds data");
    }

    [Fact]
    public async Task A_damaged_copy_is_refused_and_the_database_stays_empty()
    {
        await BackUpAsync();
        await InsideAsync("cd /backups/accounts && last=$(ls *.dump | tail -1) && cp $last broken && cp $last.seal broken.seal && printf X | dd of=broken bs=1 seek=2000 conv=notrunc");

        var restored = await RestoreAsync("from_damaged", "broken");

        restored.ExitCode.ShouldNotBe(0);
        restored.Problems.ShouldContain("damaged");
        (await DescribeAsync("from_damaged")).ShouldNotContain("COPY");
    }

    [Fact]
    public async Task Another_key_is_refused()
    {
        await BackUpAsync();
        var restored = await TryInsideAsync("BACKUP_KEY=other /opt/backup/restore.sh accounts wrong_key");
        restored.ExitCode.ShouldNotBe(0);
        restored.Problems.ShouldContain("the key is wrong");
    }

    [Theory]
    [InlineData("export BACKUP_FOLDER=/dev/shm/full; mkdir /dev/shm/full; fallocate -l $(df --output=avail -B1 /dev/shm | tail -1) /dev/shm/filler", "too full")]
    [InlineData("export BACKUP_FOLDER=/tmp/small; ulimit -f 1; trap '' XFSZ", "could not be written")]
    public async Task A_full_disk_leaves_no_half_copy(string setUp, string problem)
    {
        var copied = await TryInsideAsync($"{setUp}; /opt/backup/backup.sh accounts; status=$?; ls -A $BACKUP_FOLDER/accounts; exit $status");

        copied.ExitCode.ShouldNotBe(0);
        copied.Problems.ShouldContain(problem);
        copied.Output.Trim().ShouldBeEmpty();
    }

    [Fact]
    public async Task Old_copies_are_removed_and_new_ones_stay()
    {
        await InsideAsync("export BACKUP_FOLDER=/tmp/aged; mkdir -p /tmp/aged/accounts; cd /tmp/aged/accounts; touch 2020-01-01T00-00-00Z.dump 2020-01-01T00-00-00Z.dump.seal; /opt/backup/backup.sh accounts");
        var left = await InsideAsync("ls /tmp/aged/accounts");
        left.ShouldNotContain("2020");
        left.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.ShouldBe(2);
    }

    [Fact]
    public async Task The_first_copy_is_made_without_asking_and_reported() =>
        (await Eventually.IsTrueAsync(
            async () => (await platform.AskMetricsAsync("time() - backup_last_success_timestamp_seconds < 3600")).Contains("accounts", StringComparison.Ordinal),
            TestContext.Current.CancellationToken,
            _limit)).ShouldBeTrue();

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [GeneratedRegex(@"^\\(un)?restrict .*$", RegexOptions.Multiline)]
    private static partial Regex RandomLines();

    private Task<string> BackUpAsync(string service = Services.Accounts) =>
        InsideAsync($"/opt/backup/backup.sh {service}");

    private Task<Finished> RestoreAsync(string target, string name = "", string service = Services.Accounts) =>
        TryInsideAsync($"/opt/backup/restore.sh {service} {target} {name}");

    private async Task<string> DescribeAsync(string database) =>
        RandomLines().Replace(await InsideAsync($"pg_dump --no-owner {database}"), string.Empty);

    private Task<string> InsideAsync(string command) => platform.ComposeAsync("exec", "--no-TTY", "backup", "bash", "-c", command);

    private Task<Finished> TryInsideAsync(string command) =>
        platform.TryComposeAsync("exec", "--no-TTY", "backup", "bash", "-c", command);
}
