using Platform.ServiceDefaults;
using Platform.ServiceDefaults.SignIn;
using Platform.Support.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddSupport();

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();

await app.RunAsync();
