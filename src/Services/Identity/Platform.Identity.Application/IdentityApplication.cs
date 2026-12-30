using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Lessons;
using Platform.Identity.Application.Licences;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Application.WorkPhotos;

namespace Platform.Identity.Application;

public static class IdentityApplication
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services) =>
        services
            .AddUseCases(typeof(IdentityApplication).Assembly)
            .AddScoped<VehicleNeedsReader>()
            .AddScoped<OwnRiderRoom>()
            .AddScoped<ReadinessReader>()
            .AddScoped<Standings>()
            .AddScoped<StandingRound>()
            .AddScoped<PersonBook>()
            .AddScoped<CheckDesk>()
            .AddScoped<PaperDesk>()
            .AddScoped<RiderDesk>()
            .AddScoped<LessonLimit>()
            .AddScoped<PaperTaker>()
            .AddScoped<OwnProof>()
            .AddScoped<Leaving>()
            .AddScoped<WorkPhotoBook>()
            .AddScoped<OwnWorkPhotoRoom>()
            .AddScoped<WorkPhotoDesk>()
            .AddScoped<LicenceRound>();
}
