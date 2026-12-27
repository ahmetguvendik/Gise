using Gise.Notification.Application.Common;
using Gise.Notification.Application.Features.Queries.Campaign.Response;
using Gise.Notification.Domain.Entities;

namespace Gise.Notification.Application.Interfaces;

public interface ICampaignRepository
{
    Task AddAsync(Campaign campaign, CancellationToken cancellationToken);

    Task<PagedResult<CampaignSummary>> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken);
}
