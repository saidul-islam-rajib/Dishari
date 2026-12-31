using Platform.Live.Api.Conditions;
using Platform.Live.Api.Corrections;
using Platform.Live.Api.Dangers;
using Platform.Live.Api.DangerTypes;
using Platform.Live.Api.HoleMap;
using Platform.Live.Api.Rides;
using Platform.Live.Api.RoadLetters;
using Platform.Live.Api.Roads;
using Platform.Live.Infrastructure;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddLive();
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new ReadyCells()));

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapDangerTypes();
app.MapDangers();
app.MapHoleMap();
app.MapConditions();
app.MapRoads();
app.MapRoadLetters();
app.MapRides();
app.MapCorrections();
app.MapOwnParts();

await app.RunAsync();
