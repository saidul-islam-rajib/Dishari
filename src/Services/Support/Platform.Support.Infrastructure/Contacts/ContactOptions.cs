using System.ComponentModel.DataAnnotations;

namespace Platform.Support.Infrastructure.Contacts;

public sealed class ContactOptions
{
    public const string Section = "Contacts";

    [Required]
    [Url]
    public string StopPage { get; set; } = string.Empty;

    [Required]
    [Url]
    public string RidePage { get; set; } = string.Empty;
}
