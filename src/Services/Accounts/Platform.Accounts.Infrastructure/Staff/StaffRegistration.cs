using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Accounts.Application.Staff;
using Platform.Domain;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Accounts.Infrastructure.Staff;

public sealed class StaffOptions
{
    public const string Section = "Staff";

    [MinLength(24)]
    public string? OwnerSetupCode { get; set; }

    [Required]
    public string OwnerRoleName { get; set; } = string.Empty;
}

internal static class StaffRegistration
{
    public static void AddStaff(this IHostApplicationBuilder builder)
    {
        var options = builder.Services.AddValidated<StaffOptions>(builder.Configuration, StaffOptions.Section);
        builder.Services.AddSingleton(new StaffSetup(
            options.OwnerSetupCode is { } code ? SecretHash.Of(code) : null,
            options.OwnerRoleName));
        builder.Services.AddScoped<IStaffStore, StaffStore>();
        builder.Services.AddSingleton<IPasswords, Passwords>();
        builder.Services.AddSingleton<ISecondStep, SecondStep>();
    }
}
