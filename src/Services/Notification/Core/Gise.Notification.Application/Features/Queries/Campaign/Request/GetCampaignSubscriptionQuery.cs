using Gise.Notification.Application.Features.Queries.Campaign.Response;
using MediatR;

namespace Gise.Notification.Application.Features.Queries.Campaign.Request;

public sealed class GetCampaignSubscriptionQuery : IRequest<GetCampaignSubscriptionResponse>
{
    public string CustomerId { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool EmailVerified { get; set; }
}
