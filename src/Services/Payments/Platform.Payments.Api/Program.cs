using Platform.Payments.Api.Bank;
using Platform.Payments.Api.Cards;
using Platform.Payments.Api.Charges;
using Platform.Payments.Api.Checks;
using Platform.Payments.Api.Company;
using Platform.Payments.Api.Debts;
using Platform.Payments.Api.Payouts;
using Platform.Payments.Api.Pretend;
using Platform.Payments.Api.Refunds;
using Platform.Payments.Api.Statements;
using Platform.Payments.Infrastructure;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddPayments();

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapCompany();
app.MapCharges();
app.MapBankLines();
app.MapCards();
app.MapDebts();
app.MapPayouts();
app.MapRefunds();
app.MapChecks();
app.MapStatements();
app.MapPretend();
app.MapOwnParts();

await app.RunAsync();
