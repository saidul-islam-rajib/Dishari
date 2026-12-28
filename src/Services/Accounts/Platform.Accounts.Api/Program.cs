using Platform.Accounts.Api.Audit;
using Platform.Accounts.Api.Settings;
using Platform.Accounts.Infrastructure;
using Platform.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddAccounts();

var app = builder.Build();
app.UseServiceDefaults();
app.MapSettings();
app.MapAudit();

await app.RunAsync();
