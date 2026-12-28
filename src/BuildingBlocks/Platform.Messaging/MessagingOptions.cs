using System.ComponentModel.DataAnnotations;

namespace Platform.Messaging;

public sealed class MessagingOptions
{
    public const string Section = "Messaging";

    [Required]
    public string Service { get; set; } = string.Empty;

    [Required]
    public string Schema { get; set; } = string.Empty;

    [Range(1, 1000)]
    public int Partitions { get; set; }

    [Range(1, 10)]
    public short ReplicationFactor { get; set; }

    [MinLength(1)]
    public IReadOnlyList<TimeSpan> RetryDelays { get; set; } = [];

    [Required]
    public TimeSpan? KeepHandledFor { get; set; }

    public bool SingleCopy { get; set; }
}
