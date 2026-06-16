namespace JobsApi.Models.Domain;

public record UsageRecord(
    DateOnly Date,
    string UserId,
    string ClientType,
    int ChatConversations,
    double CreditsUsed,
    double OverageCap,
    double OverageCreditsUsed,
    bool OverageEnabled,
    string ProfileId,
    string SubscriptionTier,
    int TotalMessages);
