using Gise.Notification.Application.Features.Queries.Campaign.Response;
using MediatR;

namespace Gise.Notification.Application.Features.Queries.Campaign.Request;

public sealed class GetCampaignsQuery : IRequest<GetCampaignsResponse>
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
