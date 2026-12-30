using Platform.Identity.Api.Checks;
using Platform.Identity.Api.Lessons;
using Platform.Identity.Api.Licences;
using Platform.Identity.Api.Papers;
using Platform.Identity.Api.People;
using Platform.Identity.Api.Riders;
using Platform.Identity.Api.Rules;
using Platform.Identity.Api.WorkPhotos;
using Platform.Identity.Infrastructure;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddIdentity();

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapRules();
app.MapRiders();
app.MapPapers();
app.MapLesson();
app.MapChecks();
app.MapWorkPhotos();
app.MapPeople();
app.MapLicences();
app.MapOwnParts();

await app.RunAsync();
