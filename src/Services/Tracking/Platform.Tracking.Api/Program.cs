using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Configuration;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;
using Platform.Tracking.Api.Meetings;
using Platform.Tracking.Api.Places;
using Platform.Tracking.Api.Shares;
using Platform.Tracking.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddTracking();
builder.Services.AddValidated<InsideOptions>(builder.Configuration, InsideOptions.Section);

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapPlaces();
app.MapMeetings();
app.MapShares();
app.MapOwnParts();

await app.RunAsync();
