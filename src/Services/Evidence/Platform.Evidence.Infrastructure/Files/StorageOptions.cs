using System.ComponentModel.DataAnnotations;
using Platform.Evidence.Application.Files;

namespace Platform.Evidence.Infrastructure.Files;

public sealed class StorageOptions : IValidatableObject
{
    public const string Section = "Storage";

    [Required]
    public Uri? Address { get; set; }

    [Required]
    public string Region { get; set; } = string.Empty;

    [Required]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string Key { get; set; } = string.Empty;

    [Required]
    public TimeSpan? AnswerWithin { get; set; }

    [Required]
    public TimeSpan? MeasureEvery { get; set; }

    [Required]
    public TimeSpan? DeleteEvery { get; set; }

    [Required]
    public TimeSpan? CheckedWithin { get; set; }

    [Range(0, 10)]
    public int Retries { get; set; }

    public Dictionary<FilePlace, string> Places { get; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        Enum.GetValues<FilePlace>().Any(place => string.IsNullOrWhiteSpace(Places.GetValueOrDefault(place)))
        || Places.Values.Distinct(StringComparer.Ordinal).Count() != Places.Count
            ? [new ValidationResult("Every place needs a folder of its own.", [nameof(Places)])]
            : [];
}
