using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Platform.ServiceDefaults.Configuration;

public static class ValidatedConfiguration
{
    public static TOptions AddValidated<TOptions>(
        this IServiceCollection services,
        IConfiguration configuration,
        string section)
        where TOptions : class, new()
    {
        var options = configuration.ReadValidated<TOptions>(section);
        services.AddSingleton(options);
        return options;
    }

    public static TOptions ReadValidated<TOptions>(this IConfiguration configuration, string section)
        where TOptions : class, new()
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = new TOptions();
        var failures = new List<string>();

        try
        {
            configuration.GetSection(section).Bind(options, binder => binder.ErrorOnUnknownConfiguration = true);
        }
        catch (InvalidOperationException exception)
        {
            failures.Add($"{section}: {exception.Message}");
        }

        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        failures.AddRange(results.Select(result =>
            $"{string.Join(", ", result.MemberNames.Select(name => $"{section}:{name}"))}: {result.ErrorMessage}"));

        return failures.Count == 0
            ? options
            : throw new OptionsValidationException(section, typeof(TOptions), failures);
    }

    public static string ReadConnection(this IConfiguration configuration, string name) =>
        configuration.GetConnectionString(name) is { Length: > 0 } connection
            ? connection
            : throw new OptionsValidationException(name, typeof(string), [$"ConnectionStrings:{name} is missing."]);
}
