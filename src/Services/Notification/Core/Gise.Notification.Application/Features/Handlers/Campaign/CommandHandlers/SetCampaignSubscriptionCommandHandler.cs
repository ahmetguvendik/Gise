using System.Security.Cryptography;
using Gise.Exceptions;
using Gise.Notification.Application.Features.Commands.Campaign.Request;
using Gise.Notification.Application.Interfaces;
using Gise.Notification.Application.UnitOfWorks;
using Gise.Notification.Domain.Entities;
using MediatR;

namespace Gise.Notification.Application.Features.Handlers.Campaign.CommandHandlers;

public sealed class SetCampaignSubscriptionCommandHandler : IRequestHandler<SetCampaignSubscriptionCommand>
{
    private readonly ICampaignSubscriberRepository _subscriberRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SetCampaignSubscriptionCommandHandler(ICampaignSubscriberRepository subscriberRepository, IUnitOfWork unitOfWork)
    {
        _subscriberRepository = subscriberRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(SetCampaignSubscriptionCommand request, CancellationToken cancellationToken)
    {
        var subscriber = await _subscriberRepository.GetByCustomerIdAsync(request.CustomerId, cancellationToken);

        if (!request.Subscribed)
        {
            if (subscriber is { IsSubscribed: true })
            {
                subscriber.IsSubscribed = false;
                subscriber.UnsubscribedAt = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            return;
        }

        // Başkasının adresine kampanya gitmesin.
        if (!request.EmailVerified)
            throw ForbiddenException.CampaignEmailNotVerified();

        if (subscriber is null)
        {
            subscriber = new CampaignSubscriber
            {
                CustomerId = request.CustomerId,
                UnsubscribeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
            };
            await _subscriberRepository.AddAsync(subscriber, cancellationToken);
        }

        subscriber.Email = request.Email;
        if (!subscriber.IsSubscribed)
        {
            subscriber.IsSubscribed = true;
            subscriber.SubscribedAt = DateTime.UtcNow;
            subscriber.UnsubscribedAt = null;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
