using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Contracts.Events;
using Platform.Identity.Domain.Licences;

namespace Platform.Identity.Application.Licences;

public sealed record ServiceText(string Name, string Help);

public sealed record KnownService(string Key, IReadOnlyDictionary<string, ServiceText> Texts);

public interface IServiceList
{
    IReadOnlyList<KnownService> All { get; }
}

public interface ILicenceStore
{
    Task<IReadOnlyList<CompanyService>> ListAsync(CancellationToken cancellationToken);

    Task<CompanyService?> FindAsync(string service, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListEndedAsync(DateOnly today, CancellationToken cancellationToken);

    void Add(CompanyService service);
}

public sealed record ServiceRow(
    string Service, IReadOnlyDictionary<string, ServiceText> Texts, Licence? Licence, bool IsOn, bool IsOpen, int Version);

public sealed record ReadServices : IQuery<IReadOnlyList<ServiceRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewServices);
}

public sealed class ReadServicesHandler(IServiceList services, ILicenceStore licences, LocalCalendar calendar, TimeProvider clock)
    : IRequestHandler<ReadServices, IReadOnlyList<ServiceRow>>
{
    public async Task<Result<IReadOnlyList<ServiceRow>>> HandleAsync(ReadServices request, CancellationToken cancellationToken)
    {
        var saved = (await licences.ListAsync(cancellationToken)).ToDictionary(service => service.Service);
        var today = clock.GetDate(calendar.Zone);
        return Result.Success<IReadOnlyList<ServiceRow>>(
            [.. services.All.Select(service => saved.GetValueOrDefault(service.Key).ToRow(service, today))]);
    }
}

public sealed record OpenServices(IReadOnlyList<string> Services);

public sealed record ReadOpenServices : IQuery<OpenServices>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadOpenServicesHandler(ILicenceStore licences, LocalCalendar calendar, TimeProvider clock)
    : IRequestHandler<ReadOpenServices, OpenServices>
{
    public async Task<Result<OpenServices>> HandleAsync(ReadOpenServices request, CancellationToken cancellationToken)
    {
        var today = clock.GetDate(calendar.Zone);
        return new OpenServices(
        [
            .. (await licences.ListAsync(cancellationToken))
                .Where(service => service.IsOpen(today)).Select(service => service.Service).Order(StringComparer.Ordinal),
        ]);
    }
}

public sealed record ChangeService : ICommand<ServiceRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeServices);

    public string? Service { get; init; }

    public Licence? Licence { get; init; }

    public bool IsOn { get; init; }

    public int Version { get; init; }

    public string? Reason { get; init; }

    public AuditSubject Audit => new("services.change", Service ?? string.Empty, Reason);
}

public sealed class ChangeServiceValidator : AbstractValidator<ChangeService>
{
    public const int LongestText = 120;

    public ChangeServiceValidator(IServiceList services)
    {
        RuleFor(request => request.Service)
            .Must(service => services.All.Any(known => known.Key == service)).WithErrorCode(LicenceErrorCodes.UnknownService);
        When(request => request.Licence is not null, () =>
        {
            RuleFor(request => request.Licence!.Number).Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
                .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
            RuleFor(request => request.Licence!.GivenBy).Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
                .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
            RuleFor(request => request.Licence!.FirstDay).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
            RuleFor(request => request.Licence!.LastDay)
                .GreaterThanOrEqualTo(request => request.Licence!.FirstDay).WithErrorCode(RequestErrorCodes.OutOfRange);
        });
    }
}

public sealed class ChangeServiceHandler(
    IServiceList services,
    ILicenceStore licences,
    IIdentifierSource identifiers,
    IEventPublisher publisher,
    LocalCalendar calendar,
    TimeProvider clock) : IRequestHandler<ChangeService, ServiceRow>
{
    public async Task<Result<ServiceRow>> HandleAsync(ChangeService request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var service = await licences.FindAsync(request.Service!, cancellationToken);

        if ((service?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (service is null)
        {
            service = new CompanyService(new CompanyServiceId(identifiers.Next()), request.Service!);
            licences.Add(service);
        }

        var today = clock.GetDate(calendar.Zone);
        var changed = service.Change(request.Licence, request.IsOn, today);

        if (!changed.Succeeded)
        {
            return Result.Failure<ServiceRow>(changed.Errors);
        }

        await publisher.PublishAsync(service.ToEvent(today), service.Service);
        return service.ToRow(services.All.Single(known => known.Key == service.Service), today);
    }
}

public sealed class LicenceRound(
    ILicenceStore licences, IEventPublisher publisher, IUnitOfWork work, LocalCalendar calendar, TimeProvider clock)
{
    public async Task WatchAsync(CancellationToken cancellationToken)
    {
        var today = clock.GetDate(calendar.Zone);

        foreach (var key in await licences.ListEndedAsync(today, cancellationToken))
        {
            await work.ExecuteAsync(
                async token =>
                {
                    if (await licences.FindAsync(key, token) is { IsOn: true } service && !service.IsOpen(today))
                    {
                        service.Close();
                        await publisher.PublishAsync(service.ToEvent(today), service.Service);
                    }

                    return Result.Success(Unit.Value);
                },
                keepChangesOnFailure: false,
                cancellationToken);
        }
    }
}

internal static class ServiceViews
{
    public static ServiceRow ToRow(this CompanyService? service, KnownService known, DateOnly today) => new(
        known.Key,
        known.Texts,
        service is { HasLicence: true } ? service.Licence : null,
        service?.IsOn == true,
        service?.IsOpen(today) == true,
        service?.Version ?? 0);

    public static ServiceLicenceChanged ToEvent(this CompanyService service, DateOnly today) => new(
        service.Service, service.IsOpen(today), service.HasLicence ? service.Licence.LastDay : null, service.Version);
}
