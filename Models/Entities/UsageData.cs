using System.ComponentModel.DataAnnotations;

namespace JobsApi.Models.Entities;

public class UsageData
{
    [Key]
    public Guid Id { get; set; }

    public DateOnly Date { get; set; }

    [Required]
    [MaxLength(100)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string ClientType { get; set; } = string.Empty;

    public int ChatConversations { get; set; }

    public double CreditsUsed { get; set; }

    public double OverageCap { get; set; }

    public double OverageCreditsUsed { get; set; }

    public bool OverageEnabled { get; set; }

    [Required]
    [MaxLength(100)]
    public string ProfileId { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string SubscriptionTier { get; set; } = string.Empty;

    public int TotalMessages { get; set; }

    public DateTime CachedAt { get; set; } = DateTime.UtcNow;
}
