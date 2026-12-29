using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;

namespace Platform.ServiceDefaults.Configuration;

public sealed class CalendarOptions : IValidatableObject
{
    public const string Section = "Calendar";

    [Required]
    public string? TimeZone { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone!, out _))
        {
            yield return new ValidationResult($"The time zone {TimeZone} doesn't exist.", [nameof(TimeZone)]);
        }
    }
}

public static class CalendarRegistration
{
    public static void AddCalendar(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = builder.Services.AddValidated<CalendarOptions>(builder.Configuration, CalendarOptions.Section);
        builder.Services.AddSingleton(new LocalCalendar(TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone!)));
    }
}
