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
app.MapOwnParts();

await app.RunAsync();
