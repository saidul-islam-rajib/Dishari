using Platform.Live.Infrastructure;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.SignIn;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddLive();

var app = builder.Build();
app.UseServiceDefaults();
app.UseAuthentication();

await app.RunAsync();
