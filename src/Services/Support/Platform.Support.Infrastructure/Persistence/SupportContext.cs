using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Settings;
using Platform.Support.Domain;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Numbers;
using Platform.Support.Domain.Offices;
using Platform.Support.Domain.Safety;
using Platform.Support.Domain.Sharing;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Infrastructure.Persistence;

public sealed class SupportContext(DbContextOptions<SupportContext> options)
    : ServiceContext(options, SupportDomain.Assembly, typeof(SupportContext).Assembly)
{
    private const string TicketNumbers = "ticket_numbers";
    private const long FirstTicketNumber = 1001;
    private const string VisitNumbers = "visit_numbers";
    private const long FirstVisitNumber = 101;

    internal DbSet<CheckedNumber> CheckedNumbers => Set<CheckedNumber>();

    internal DbSet<EmergencyContact> EmergencyContacts => Set<EmergencyContact>();

    internal DbSet<ContactAsk> ContactAsks => Set<ContactAsk>();

    internal DbSet<EmergencyAlert> EmergencyAlerts => Set<EmergencyAlert>();

    internal DbSet<AlertMessage> AlertMessages => Set<AlertMessage>();

    internal DbSet<AlertStep> AlertSteps => Set<AlertStep>();

    internal DbSet<DutyMember> DutyMembers => Set<DutyMember>();

    internal DbSet<SupportTicket> Tickets => Set<SupportTicket>();

    internal DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();

    internal DbSet<TicketStep> TicketSteps => Set<TicketStep>();

    internal DbSet<SupportOffice> SupportOffices => Set<SupportOffice>();

    internal DbSet<OfficeVisit> OfficeVisits => Set<OfficeVisit>();

    internal DbSet<SupportMember> SupportMembers => Set<SupportMember>();

    internal DbSet<ShareChoice> ShareChoices => Set<ShareChoice>();

    internal DbSet<ShareMessage> ShareMessages => Set<ShareMessage>();

    internal DbSet<SafetyQuestion> SafetyQuestions => Set<SafetyQuestion>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(TicketNumbers).StartsAt(FirstTicketNumber);
        modelBuilder.HasSequence<long>(VisitNumbers).StartsAt(FirstVisitNumber);
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
