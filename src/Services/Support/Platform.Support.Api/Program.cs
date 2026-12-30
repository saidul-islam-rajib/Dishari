using Platform.Messages;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;
using Platform.Support.Api.Alerts;
using Platform.Support.Api.Contacts;
using Platform.Support.Api.Numbers;
using Platform.Support.Api.Offices;
using Platform.Support.Api.Safety;
using Platform.Support.Api.Sharing;
using Platform.Support.Api.Tickets;
using Platform.Support.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddSupport();

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapNumbers();
app.MapContacts();
app.MapAlerts();
app.MapTickets();
app.MapOffices();
app.MapSafety();
app.MapSharing();
app.MapOwnParts();
app.MapPretendMessages();

await app.RunAsync();
