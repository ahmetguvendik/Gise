using Gise.Notification.Application.Common;

namespace Gise.Notification.Application.Features.Queries.Campaign.Response;

public sealed class GetCampaignsResponse
{
    public int SubscriberCount { get; set; }
    public PagedResult<CampaignSummary> Campaigns { get; set; } = new();
}

public sealed class CampaignSummary
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool Preparing { get; set; }
    public int RecipientCount { get; set; }
    public int SentCount { get; set; }
    public int SkippedCount { get; set; }
    public int FailedCount { get; set; }
}
