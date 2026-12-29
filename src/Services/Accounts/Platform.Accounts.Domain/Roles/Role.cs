using Platform.Accounts.Domain.Accounts;
using Platform.Domain;

namespace Platform.Accounts.Domain.Roles;

public readonly record struct RoleId(Guid Value) : IEntityId<RoleId>
{
    public static RoleId From(Guid value) => new(value);
}

public static class RoleErrorCodes
{
    public const string Unknown = "roles.unknown";
    public const string WrongName = "roles.wrong_name";
    public const string NameTaken = "roles.name_taken";
    public const string UnknownPermission = "roles.unknown_permission";
    public const string Fixed = "roles.fixed";
    public const string InUse = "roles.in_use";
    public const string LastOwner = "roles.last_owner";
    public const string AlreadyGiven = "roles.already_given";
    public const string NotGiven = "roles.not_given";
    public const string BeyondOwn = "roles.beyond_own";
}

public sealed record RoleName : SingleValue<string>
{
    public const int MaximumLength = 60;

    private RoleName(string value)
        : base(value)
    {
    }

    public string Key => Value.ToUpperInvariant();

    public static Result<RoleName> Create(string? value)
    {
        var name = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        return name.Length is > 0 and <= MaximumLength && !name.Any(char.IsControl)
            ? new RoleName(name)
            : new Error(
                RoleErrorCodes.WrongName,
                ErrorKind.Invalid,
                "name",
                new Dictionary<string, object> { ["maximum"] = MaximumLength });
    }
}

public sealed class RoleGrant
{
    public required RoleId RoleId { get; init; }

    public required AccountId AccountId { get; init; }

    public required DateTimeOffset GivenAt { get; init; }
}

public sealed class Role : AggregateRoot<RoleId>
{
    private Role(RoleId id, RoleName name, IEnumerable<string> permissions, bool isOwner)
        : base(id)
    {
        IsOwner = isOwner;
        Set(name, permissions);
    }

    private Role()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string NameKey { get; private set; } = string.Empty;

    public IReadOnlyList<string> Permissions { get; private set; } = [];

    public bool IsOwner { get; private set; }

    public int People { get; private set; }

    public int Version { get; private set; }

    public static Role Create(RoleId id, RoleName name, IEnumerable<string> permissions) =>
        new(id, name, permissions, isOwner: false);

    public static Role CreateOwner(RoleId id, RoleName name) => new(id, name, [], isOwner: true);

    public Result<Unit> Change(RoleName name, IEnumerable<string> permissions)
    {
        if (IsOwner)
        {
            return new Error(RoleErrorCodes.Fixed, ErrorKind.Conflict);
        }

        Set(name, permissions);
        return Unit.Value;
    }

    public Result<Unit> CheckDeletion(bool removeFromPeople)
    {
        if (IsOwner)
        {
            return new Error(RoleErrorCodes.Fixed, ErrorKind.Conflict);
        }

        return People == 0 || removeFromPeople
            ? Unit.Value
            : new Error(
                RoleErrorCodes.InUse,
                ErrorKind.Conflict,
                details: new Dictionary<string, object> { ["people"] = People });
    }

    public RoleGrant Give(AccountId accountId, DateTimeOffset now)
    {
        People++;
        return new RoleGrant { RoleId = Id, AccountId = accountId, GivenAt = now };
    }

    public Result<Unit> Take()
    {
        if (IsOwner && People == 1)
        {
            return new Error(RoleErrorCodes.LastOwner, ErrorKind.Conflict);
        }

        People--;
        return Unit.Value;
    }

    private void Set(RoleName name, IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name.Value;
        NameKey = name.Key;
        Permissions = [.. permissions.Distinct().Order(StringComparer.Ordinal)];
        Version++;
    }
}
