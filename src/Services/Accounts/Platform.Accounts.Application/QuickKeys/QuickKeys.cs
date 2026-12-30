using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.QuickKeys;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.QuickKeys;

public interface IQuickKeyStore
{
    Task<QuickKey?> FindAsync(PhoneId phoneId, CancellationToken cancellationToken);

    Task RemoveAsync(AccountId accountId, PhoneId? except, CancellationToken cancellationToken);

    void Add(QuickKey key);

    void Remove(QuickKey key);
}

public sealed record KeepQuickKey(PhoneProof? Phone, byte[]? PublicKey) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class KeepQuickKeyHandler(
    PhoneGuard phones,
    IQuickKeyStore keys,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<KeepQuickKey, Unit>
{
    public async Task<Result<Unit>> HandleAsync(KeepQuickKey request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!(await settings.ReadAsync(cancellationToken)).Switch(AccountSettings.QuickSignIn))
        {
            return new Error(QuickKeyErrorCodes.SwitchedOff, ErrorKind.Conflict);
        }

        var phone = await phones.FindAsync(request.Phone, cancellationToken);

        if (!phone.Succeeded)
        {
            return Result.Failure<Unit>(phone.Errors);
        }

        var key = QuickKey.Create(
            new QuickKeyId(identifiers.Next()),
            new AccountId(user.AccountId!.Value),
            phone.Value.Id,
            request.PublicKey,
            clock.GetUtcNow());

        if (!key.Succeeded)
        {
            return Result.Failure<Unit>(key.Errors);
        }

        if (await keys.FindAsync(phone.Value.Id, cancellationToken) is { } old)
        {
            keys.Remove(old);
        }

        keys.Add(key.Value);
        return Unit.Value;
    }
}

public sealed record DropQuickKey(PhoneProof? Phone) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class DropQuickKeyHandler(PhoneGuard phones, IQuickKeyStore keys) : IRequestHandler<DropQuickKey, Unit>
{
    public async Task<Result<Unit>> HandleAsync(DropQuickKey request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var phone = await phones.FindAsync(request.Phone, cancellationToken);

        if (!phone.Succeeded)
        {
            return Result.Failure<Unit>(phone.Errors);
        }

        if (await keys.FindAsync(phone.Value.Id, cancellationToken) is { } key)
        {
            keys.Remove(key);
        }

        return Unit.Value;
    }
}

public sealed record QuickQuestion(byte[] Question);

public sealed record AskQuickQuestion(PhoneProof? Phone) : ICommand<QuickQuestion>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class QuickKeyFinder(PhoneGuard phones, IQuickKeyStore keys, ISettings settings)
{
    public async Task<Result<QuickKey>> FindAsync(PhoneProof? proof, CancellationToken cancellationToken)
    {
        if (!(await settings.ReadAsync(cancellationToken)).Switch(AccountSettings.QuickSignIn))
        {
            return new Error(QuickKeyErrorCodes.SwitchedOff, ErrorKind.Conflict);
        }

        var phone = await phones.FindAsync(proof, cancellationToken);

        if (!phone.Succeeded)
        {
            return Result.Failure<QuickKey>(phone.Errors);
        }

        return await keys.FindAsync(phone.Value.Id, cancellationToken) is { } key
            ? key
            : new Error(QuickKeyErrorCodes.Unknown, ErrorKind.NotFound);
    }
}

public sealed class AskQuickQuestionHandler(QuickKeyFinder keys, ISettings settings, TimeProvider clock)
    : IRequestHandler<AskQuickQuestion, QuickQuestion>
{
    public async Task<Result<QuickQuestion>> HandleAsync(AskQuickQuestion request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var key = await keys.FindAsync(request.Phone, cancellationToken);

        if (!key.Succeeded)
        {
            return Result.Failure<QuickQuestion>(key.Errors);
        }

        var lifetime = (await settings.ReadAsync(cancellationToken)).Seconds(AccountSettings.QuickQuestionSeconds);
        return new QuickQuestion(key.Value.Ask(lifetime, clock.GetUtcNow()));
    }
}

public sealed record SignInQuickly(PhoneProof? Phone, byte[]? Answer) : ICommand<OpenSession>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class SignInQuicklyHandler(
    QuickKeyFinder keys,
    ISessionStore sessions,
    SessionKeeper keeper,
    ISettings settings,
    TimeProvider clock) : IRequestHandler<SignInQuickly, OpenSession>
{
    public async Task<Result<OpenSession>> HandleAsync(SignInQuickly request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var key = await keys.FindAsync(request.Phone, cancellationToken);

        if (!key.Succeeded)
        {
            return Result.Failure<OpenSession>(key.Errors);
        }

        var answered = key.Value.Answer(request.Answer, clock.GetUtcNow());

        if (!answered.Succeeded)
        {
            return Result.Failure<OpenSession>(answered.Errors);
        }

        if ((await settings.ReadAsync(cancellationToken)).Switch(AccountSettings.OnePhone))
        {
            keeper.End(await sessions.ListOpenAsync(key.Value.AccountId, cancellationToken), SessionEnd.AccountMoved);
        }

        return await keeper.StartAsync(key.Value.AccountId, key.Value.PhoneId, twoSteps: false, cancellationToken);
    }
}
