using Gise.Contracts.Events;
using Gise.Notification.Application.Features.Commands.Campaign.Request;
using Gise.Notification.Application.Features.Commands.Campaign.Response;
using Gise.Notification.Application.Interfaces;
using Gise.Notification.Application.UnitOfWorks;
using MediatR;

namespace Gise.Notification.Application.Features.Handlers.Campaign.CommandHandlers;

public sealed class CreateCampaignCommandHandler : IRequestHandler<CreateCampaignCommand, CreateCampaignResponse>
{
    private readonly ICampaignRepository _campaignRepository;
    private readonly IOutboxMessageRepository _outboxMessageRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CreateCampaignCommandHandler(
        ICampaignRepository campaignRepository,
        IOutboxMessageRepository outboxMessageRepository,
        IUnitOfWork unitOfWork)
    {
        _campaignRepository = campaignRepository;
        _outboxMessageRepository = outboxMessageRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreateCampaignResponse> Handle(CreateCampaignCommand request, CancellationToken cancellationToken)
    {
        var campaign = new Domain.Entities.Campaign
        {
            Title = request.Title,
            Description = request.Description,
            CreatedBy = request.CreatedBy
        };

        await _campaignRepository.AddAsync(campaign, cancellationToken);
        await _outboxMessageRepository.AddCampaignEventAsync(campaign.Id, new CampaignCreated { CampaignId = campaign.Id }, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreateCampaignResponse { Id = campaign.Id };
    }
}
