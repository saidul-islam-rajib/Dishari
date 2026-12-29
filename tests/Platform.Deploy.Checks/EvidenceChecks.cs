using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class EvidenceChecks(DeployedPlatform platform)
{
    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(1);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_picture_sent_from_a_phone_is_checked()
    {
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Rafi");
        var picture = await File.ReadAllBytesAsync(Path.Combine(DeployedPlatform.Root, "tests", "pictures", "road.jpg"), Token);

        var upload = await PlatformClient.UploadAsync(person, picture);

        (await Eventually.IsTrueAsync(
            async () => await PlatformClient.ReadStateAsync(person, upload) == "Checked", Token, _limit)).ShouldBeTrue();
    }
}
