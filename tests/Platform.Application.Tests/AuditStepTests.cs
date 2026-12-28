using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Platform.Domain;

namespace Platform.Application.Tests;

public sealed class AuditStepTests
{
    private static readonly Guid _account = Guid.CreateVersion7();
    private readonly IAuditTrail _trail = Substitute.For<IAuditTrail>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly List<AuditRecord> _together = [];
    private readonly List<AuditRecord> _separate = [];

    public AuditStepTests()
    {
        _user.AccountId.Returns(_account);
        _user.HasTwoSteps.Returns(true);
        _trail.AddAsync(Arg.Do<AuditRecord>(_together.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _trail.AddSeparatelyAsync(Arg.Do<AuditRecord>(_separate.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task Success_is_kept_together_with_the_change()
    {
        await SendAsync(new CloseShop(" Holiday ", CloseShop.Works));

        var record = _together.ShouldHaveSingleItem();
        (record.By, record.Action, record.Target, record.Reason).ShouldBe((_account, "shop.close", "shop", "Holiday"));
        record.Failures.ShouldBeEmpty();
        _separate.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_refusal_is_kept_separately()
    {
        await SendAsync(new CloseShop("Holiday", CloseShop.Refuses));

        _together.ShouldBeEmpty();
        _separate.ShouldHaveSingleItem().Failures.ShouldBe([CloseShop.Refuses]);
    }

    [Fact]
    public async Task A_crash_is_recorded_and_still_reported()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => SendAsync(new CloseShop("Holiday", CloseShop.Crashes)));

        _separate.ShouldHaveSingleItem().Failures.ShouldBe([RequestErrorCodes.Unexpected]);
    }

    [Fact]
    public async Task A_long_reason_is_refused_and_shortened_in_the_record()
    {
        var longest = new string('a', AuditSubject.MaximumReasonLength);

        (await SendAsync(new CloseShop(longest, CloseShop.Works))).Succeeded.ShouldBeTrue();
        (await SendAsync(new CloseShop(longest + "b", CloseShop.Works))).Errors[0].Code.ShouldBe(RequestErrorCodes.TooLong);

        _separate.ShouldHaveSingleItem().Reason.ShouldBe(longest);
    }

    [Fact]
    public async Task A_guest_leaves_no_record()
    {
        _user.AccountId.Returns((Guid?)null);

        (await SendAsync(new CloseShop(null, CloseShop.Works))).Succeeded.ShouldBeFalse();

        _separate.ShouldBeEmpty();
        _together.ShouldBeEmpty();
    }

    private async Task<Result<Unit>> SendAsync(CloseShop command)
    {
        await using var services = new ServiceCollection()
            .AddUseCases(typeof(CloseShop).Assembly)
            .AddSingleton(_trail)
            .AddSingleton(_user)
            .AddSingleton(Substitute.For<IPermissionChecker>())
            .AddSingleton<Notebook>()
            .AddSingleton<IUnitOfWork, NotebookUnitOfWork>()
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .SendAsync<CloseShop, Unit>(command, TestContext.Current.CancellationToken);
    }
}

internal sealed record CloseShop(string? Reason, string Outcome) : ICommand<Unit>, IAudited
{
    public const string Works = "works";
    public const string Refuses = "sample.refused";
    public const string Crashes = "crashes";

    public static AccessRule Access => AccessRule.SignedIn;

    public AuditSubject Audit => new("shop.close", "shop", Reason);
}

internal sealed class CloseShopHandler : IRequestHandler<CloseShop, Unit>
{
    public Task<Result<Unit>> HandleAsync(CloseShop request, CancellationToken cancellationToken) => request.Outcome switch
    {
        CloseShop.Works => Task.FromResult(Result.Success(Unit.Value)),
        CloseShop.Refuses => Task.FromResult(Result.Failure<Unit>(new Error(CloseShop.Refuses, ErrorKind.Conflict))),
        _ => throw new InvalidOperationException(CloseShop.Crashes),
    };
}
