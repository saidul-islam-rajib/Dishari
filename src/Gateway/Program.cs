using Platform.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);

var app = builder.Build();
app.UseServiceDefaults();

await app.RunAsync();
