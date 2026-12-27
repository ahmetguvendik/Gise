using Gise.Notification.Application.Features.Commands.Campaign.Response;
using MediatR;

namespace Gise.Notification.Application.Features.Commands.Campaign.Request;

public sealed class CreateCampaignCommand : IRequest<CreateCampaignResponse>
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string CreatedBy { get; set; } = string.Empty;
}
