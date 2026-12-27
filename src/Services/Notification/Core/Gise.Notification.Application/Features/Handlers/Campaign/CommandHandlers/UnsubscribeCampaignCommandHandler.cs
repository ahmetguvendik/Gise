using Gise.Exceptions;
using Gise.Notification.Application.Features.Commands.Campaign.Request;
using Gise.Notification.Application.Interfaces;
using Gise.Notification.Application.UnitOfWorks;
using MediatR;

namespace Gise.Notification.Application.Features.Handlers.Campaign.CommandHandlers;

public sealed class UnsubscribeCampaignCommandHandler : IRequestHandler<UnsubscribeCampaignCommand>
{
    private readonly ICampaignSubscriberRepository _subscriberRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UnsubscribeCampaignCommandHandler(ICampaignSubscriberRepository subscriberRepository, IUnitOfWork unitOfWork)
    {
        _subscriberRepository = subscriberRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(UnsubscribeCampaignCommand request, CancellationToken cancellationToken)
    {
        var subscriber = await _subscriberRepository.GetByTokenAsync(request.Token, cancellationToken)
            ?? throw NotFoundException.CampaignUnsubscribeLink();

        if (!subscriber.IsSubscribed)
            return;

        subscriber.IsSubscribed = false;
        subscriber.UnsubscribedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
