using Gise.Notification.Application.Features.Queries.Campaign.Request;
using Gise.Notification.Application.Features.Queries.Campaign.Response;
using Gise.Notification.Application.Interfaces;
using MediatR;

namespace Gise.Notification.Application.Features.Handlers.Campaign.QueryHandlers;

public sealed class GetCampaignsQueryHandler : IRequestHandler<GetCampaignsQuery, GetCampaignsResponse>
{
    private readonly ICampaignRepository _campaignRepository;
    private readonly ICampaignSubscriberRepository _subscriberRepository;

    public GetCampaignsQueryHandler(ICampaignRepository campaignRepository, ICampaignSubscriberRepository subscriberRepository)
    {
        _campaignRepository = campaignRepository;
        _subscriberRepository = subscriberRepository;
    }

    public async Task<GetCampaignsResponse> Handle(GetCampaignsQuery request, CancellationToken cancellationToken)
        => new()
        {
            SubscriberCount = await _subscriberRepository.CountSubscribedAsync(cancellationToken),
            Campaigns = await _campaignRepository.GetPageAsync(request.Page, request.PageSize, cancellationToken)
        };
}
