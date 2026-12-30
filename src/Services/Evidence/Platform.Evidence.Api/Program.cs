using Platform.Evidence.Api.Misuse;
using Platform.Evidence.Api.Models;
using Platform.Evidence.Api.Reports;
using Platform.Evidence.Api.Rides;
using Platform.Evidence.Api.Training;
using Platform.Evidence.Api.Uploads;
using Platform.Evidence.Api.Visits;
using Platform.Evidence.Infrastructure;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddEvidence();

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapUploads();
app.MapFiles();
app.MapStorage();
app.MapReports();
app.MapReviews();
app.MapRides();
app.MapMisuse();
app.MapVisits();
app.MapTraining();
app.MapModels();
app.MapOwnParts();

await app.RunAsync();
