using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Senders;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Senders;

public sealed class SenderTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_a_number_or_an_age_nothing_is_sent()
    {
        await using var app = new EvidenceApp(containers);
        using var guest = app.CreateClient();
        using var person = app.SignIn(out _);

        (await new SampleFile().StartAsync(guest)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await TryAsync(person)).ShouldBe([UploadErrorCodes.AgeNeeded]);
    }

    [Fact]
    public async Task A_child_sends_only_while_a_guardian_agrees_or_from_the_birthday_on()
    {
        await using var app = new EvidenceApp(containers);
        using var child = app.SignIn(out var account);
        var birthday = app.Clock.GetUtcNow().AddDays(2);
        await app.LearnAsync(new AgeChanged(account, birthday, HasGuardian: false, 1));
        (await TryAsync(child)).ShouldBe([UploadErrorCodes.GuardianNeeded]);

        await app.LearnAsync(new AgeChanged(account, birthday, HasGuardian: true, 2));
        var file = new SampleFile();
        await (await file.StartAsync(child)).ReadAsync<UploadView>();
        await (await file.SendPartAsync(child, 1)).ReadAsync<PartKept>();

        await app.LearnAsync(new AgeChanged(account, birthday, HasGuardian: false, 3));
        (await (await file.FinishAsync(child)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.GuardianNeeded]);
        (await TryAsync(child)).ShouldBe([UploadErrorCodes.GuardianNeeded]);

        app.Clock.Move(TimeSpan.FromDays(2));
        await (await file.FinishAsync(child)).ReadAsync<UploadView>();
    }

    [Fact]
    public async Task Somebody_without_a_number_confirms_one_first()
    {
        await using var app = new EvidenceApp(containers);
        using var person = app.SignIn(out var account);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1, HasNumber: false));
        (await TryAsync(person)).ShouldBe([UploadErrorCodes.NumberNeeded]);

        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 2));

        (await new SampleFile().StartAsync(person)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Old_news_changes_nothing()
    {
        await using var app = new EvidenceApp(containers);
        using var child = app.SignIn(out var account);
        var birthday = app.Clock.GetUtcNow().AddDays(2);
        await app.LearnAsync(new AgeChanged(account, birthday, HasGuardian: false, 3));

        await app.LearnAsync(new AgeChanged(account, birthday, HasGuardian: true, 2));
        await app.LearnAsync(new AgeChanged(account, birthday, HasGuardian: true, 3));

        (await TryAsync(child)).ShouldBe([UploadErrorCodes.GuardianNeeded]);
    }

    [Fact]
    public async Task News_comes_through_the_queue_and_a_deleted_person_sends_nothing()
    {
        await using var app = new EvidenceApp(containers);
        using var person = app.SignIn(out var account);

        await PublishAsync(app, account, new AgeChanged(account, null, HasGuardian: false, 1));
        (await Eventually.IsTrueAsync(async () => (await TryAsync(person)).Length == 0, Token)).ShouldBeTrue();
        await PublishAsync(app, account, new AccountDeleted(account, app.Clock.GetUtcNow()));
        (await Eventually.IsTrueAsync(async () => (await TryAsync(person)).Length > 0, Token)).ShouldBeTrue();

        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 2));
        await app.LeaveAsync(account);
        (await TryAsync(person)).ShouldBe([UploadErrorCodes.AgeNeeded]);
    }

    private static async Task<string[]> TryAsync(HttpClient person)
    {
        using var response = await new SampleFile().StartAsync(person);
        return response.IsSuccessStatusCode ? [] : await response.ReadCodesAsync();
    }

    private static Task<Result<Unit>> PublishAsync<T>(EvidenceApp app, Guid account, T change)
        where T : class =>
        app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async _ =>
            {
                await services.GetRequiredService<IEventPublisher>().PublishAsync(change, account.ToString());
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            Token));
}
