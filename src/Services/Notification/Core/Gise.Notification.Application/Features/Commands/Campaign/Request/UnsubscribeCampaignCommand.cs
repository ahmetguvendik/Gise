using MediatR;

namespace Gise.Notification.Application.Features.Commands.Campaign.Request;

public sealed class UnsubscribeCampaignCommand : IRequest
{
    public string Token { get; set; } = string.Empty;
}
