using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings.Contracts;

namespace Platform.Settings;

public static class SettingRegistration
{
    public static IHostApplicationBuilder AddSettings<TContext>(this IHostApplicationBuilder builder, Assembly service)
        where TContext : DbContext
    {
        builder.AddCurrentSettings(service);
        builder.Services.AddScoped<IKnownSettings, KnownSettings<TContext>>();
        builder.Services.AddScoped<ISettingSource, KnownSettings<TContext>>();
        builder.Services.AddHostedService<SettingAnnouncer>();
        return builder;
    }

    public static IHostApplicationBuilder AddCurrentSettings(this IHostApplicationBuilder builder, Assembly service)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddValidated<SettingOptions>(builder.Configuration, SettingOptions.Section);
        builder.Services.AddSingleton(SettingDeclarations.ReadFrom(service));
        builder.Services.AddSingleton<ISettings, CurrentSettings>();
        return builder;
    }
}
