using MediatR;

namespace Gise.Notification.Application.Features.Commands.Campaign.Request;

public sealed class SetCampaignSubscriptionCommand : IRequest
{
    public bool Subscribed { get; set; }

    public string CustomerId { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool EmailVerified { get; set; }
}
