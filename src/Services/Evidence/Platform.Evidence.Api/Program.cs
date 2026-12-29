using Platform.Evidence.Api.Reports;
using Platform.Evidence.Api.Uploads;
using Platform.Evidence.Infrastructure;
using Platform.ServiceDefaults;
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

await app.RunAsync();
