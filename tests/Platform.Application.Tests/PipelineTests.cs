using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Platform.Domain;

namespace Platform.Application.Tests;

public sealed class PipelineTests : IDisposable
{
    private static readonly Guid _account = Guid.CreateVersion7();
    private readonly Notebook _notebook = new();
    private readonly NotebookUnitOfWork _unitOfWork;
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IPermissionChecker _permissions = Substitute.For<IPermissionChecker>();
    private readonly ServiceProvider _services;

    public PipelineTests()
    {
        _unitOfWork = new NotebookUnitOfWork(_notebook);
        _user.AccountId.Returns(_account);
        _user.HasTwoSteps.Returns(true);
        _permissions.IsAllowedAsync(_account, SaveNote.Permission, Arg.Any<CancellationToken>()).Returns(true);
        _services = new ServiceCollection()
            .AddUseCases(typeof(PipelineTests).Assembly)
            .AddSingleton(_notebook)
            .AddSingleton(_user)
            .AddSingleton(_permissions)
            .AddSingleton<IUnitOfWork>(_unitOfWork)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task An_allowed_valid_command_is_saved()
    {
        var result = await SendAsync<SaveNote, string>(new SaveNote("one", 1));

        result.Value.ShouldBe("one");
        _notebook.Saved.ShouldBe(["one"]);
    }

    [Fact]
    public async Task Every_validation_error_is_returned_together()
    {
        var result = await SendAsync<SaveNote, string>(new SaveNote("far too long", 10));

        result.Errors.ShouldBe(
        [
            new Error(RequestErrorCodes.TooLong, ErrorKind.Invalid, "title", Details(("minLength", 0), ("maxLength", 5))),
            new Error(RequestErrorCodes.OutOfRange, ErrorKind.Invalid, "size", Details(("from", 1), ("to", 9))),
        ]);
        _notebook.Saved.ShouldBeEmpty();
        _unitOfWork.Transactions.ShouldBe(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task An_empty_required_field_is_refused(string? title)
    {
        var result = await SendAsync<SaveNote, string>(new SaveNote(title, 1));

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe(RequestErrorCodes.Required);
    }

    [Fact]
    public async Task A_guest_must_sign_in_first()
    {
        _user.AccountId.Returns((Guid?)null);

        (await SendAsync<SaveNote, string>(new SaveNote(null, 0))).Errors
            .ShouldBe([new Error(RequestErrorCodes.SignInRequired, ErrorKind.Unauthenticated)]);
        (await SendAsync<ReadNotes, int>(new ReadNotes())).Errors
            .ShouldBe([new Error(RequestErrorCodes.SignInRequired, ErrorKind.Unauthenticated)]);
    }

    [Fact]
    public async Task Missing_permission_is_refused_before_the_input_is_checked()
    {
        _permissions.IsAllowedAsync(_account, SaveNote.Permission, Arg.Any<CancellationToken>()).Returns(false);

        var result = await SendAsync<SaveNote, string>(new SaveNote(null, 0));

        result.Errors.ShouldBe([new Error(RequestErrorCodes.NotAllowed, ErrorKind.Forbidden)]);
        _notebook.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_permission_needs_a_sign_in_with_two_steps()
    {
        _user.HasTwoSteps.Returns(false);

        (await SendAsync<SaveNote, string>(new SaveNote("one", 1))).Errors
            .ShouldBe([new Error(RequestErrorCodes.TwoStepsRequired, ErrorKind.Forbidden)]);
        _notebook.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Anyone_can_send_an_open_command()
    {
        _user.AccountId.Returns((Guid?)null);

        (await SendAsync<CountTry, Unit>(new CountTry(false))).Succeeded.ShouldBeTrue();
        await _permissions.DidNotReceiveWithAnyArgs().IsAllowedAsync(default, default!, Token);
    }

    [Fact]
    public async Task A_failure_halfway_is_rolled_back()
    {
        _notebook.Respond = _ => new Error(CountTryHandler.Wrong, ErrorKind.Conflict);

        (await SendAsync<SaveNote, string>(new SaveNote("one", 1))).Succeeded.ShouldBeFalse();
        _notebook.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_crash_halfway_is_rolled_back()
    {
        _notebook.Respond = _ => throw new InvalidOperationException();

        await Should.ThrowAsync<InvalidOperationException>(() => SendAsync<SaveNote, string>(new SaveNote("one", 1)));
        _notebook.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_command_can_keep_its_changes_when_it_fails()
    {
        (await SendAsync<CountTry, Unit>(new CountTry(true))).Succeeded.ShouldBeFalse();

        _notebook.Saved.ShouldBe(["try"]);
    }

    [Fact]
    public async Task A_query_opens_no_transaction()
    {
        (await SendAsync<ReadNotes, int>(new ReadNotes())).Value.ShouldBe(0);

        _unitOfWork.Transactions.ShouldBe(0);
    }

    [Fact]
    public async Task A_cancelled_request_changes_nothing()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => SendAsync<SaveNote, string>(new SaveNote("one", 1), source.Token));
        _notebook.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_request_cancelled_halfway_is_rolled_back()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _notebook.Respond = token =>
        {
            source.Cancel();
            token.ThrowIfCancellationRequested();
            return "one";
        };

        await Should.ThrowAsync<OperationCanceledException>(
            () => SendAsync<SaveNote, string>(new SaveNote("one", 1), source.Token));
        _notebook.Saved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void A_permission_rule_needs_a_name(string? permission)
    {
        Should.Throw<ArgumentException>(() => AccessRule.WithPermission(permission!));
    }

    [Theory]
    [InlineData("Title", "title")]
    [InlineData("Address.PostCode", "address.postCode")]
    [InlineData("Items[0].Name", "items[0].name")]
    [InlineData("", "")]
    public void Field_names_match_the_public_form(string name, string expected)
    {
        FieldName.ToPublic(name).ShouldBe(expected);
    }

    private static Dictionary<string, object> Details(params (string Name, object Value)[] details) =>
        details.ToDictionary(detail => detail.Name, detail => detail.Value);

    private async Task<Result<TResponse>> SendAsync<TRequest, TResponse>(TRequest request, CancellationToken? token = null)
        where TRequest : IRequest<TResponse>
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .SendAsync<TRequest, TResponse>(request, token ?? Token);
    }
}
