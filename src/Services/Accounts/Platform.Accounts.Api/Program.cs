using Platform.Accounts.Api.Agreements;
using Platform.Accounts.Api.Audit;
using Platform.Accounts.Api.Codes;
using Platform.Accounts.Api.Memberships;
using Platform.Accounts.Api.PersonalParts;
using Platform.Accounts.Api.Phones;
using Platform.Accounts.Api.Pretend;
using Platform.Accounts.Api.Recoveries;
using Platform.Accounts.Api.Roles;
using Platform.Accounts.Api.Sessions;
using Platform.Accounts.Api.Settings;
using Platform.Accounts.Api.Staff;
using Platform.Accounts.Infrastructure;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.SignIn;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddAccounts();

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapSettings();
app.MapAudit();
app.MapPhones();
app.MapCodes();
app.MapTokens();
app.MapSessions();
app.MapRecoveries();
app.MapRoles();
app.MapStaff();
app.MapOwnData();
app.MapAgreements();
app.MapMemberships();
app.MapPretendMessages();

await app.RunAsync();
