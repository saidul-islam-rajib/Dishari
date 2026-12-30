using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;
using Platform.Talk.Api.Calls;
using Platform.Talk.Api.Chats;
using Platform.Talk.Api.Notices;
using Platform.Talk.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddTalk();

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapChanges();
app.MapChats();
app.MapCalls();
app.MapNotices();
app.MapOwnParts();

await app.RunAsync();
