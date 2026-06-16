using System.ComponentModel.DataAnnotations;

namespace JobsApi.Models.Entities;

public class UsageCacheMetadata
{
    [Key]
    public DateOnly Date { get; set; }

    public int RecordCount { get; set; }

    public DateTime CachedAt { get; set; } = DateTime.UtcNow;
}
