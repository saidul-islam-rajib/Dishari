using Platform.Rides.Api.Areas;
using Platform.Rides.Api.Cancelling;
using Platform.Rides.Api.Fines;
using Platform.Rides.Api.Offers;
using Platform.Rides.Api.Prices;
using Platform.Rides.Api.Ratings;
using Platform.Rides.Api.Routes;
using Platform.Rides.Api.Trips;
using Platform.Rides.Api.Work;
using Platform.Rides.Infrastructure;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Configuration;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.SignIn;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);
builder.AddTokenReading();
builder.AddRides();
builder.Services.AddValidated<InsideOptions>(builder.Configuration, InsideOptions.Section);

var app = builder.Build();
app.UseServiceDefaults();
app.UseOpenSessions();
app.MapAreas();
app.MapPrices();
app.MapTrips();
app.MapOffers();
app.MapCancelling();
app.MapFines();
app.MapRatings();
app.MapTripFacts();
app.MapRoads();
app.MapWork();
app.MapOwnParts();

await app.RunAsync();
