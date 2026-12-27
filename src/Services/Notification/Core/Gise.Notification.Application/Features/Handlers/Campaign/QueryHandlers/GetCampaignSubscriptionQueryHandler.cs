using Gise.Notification.Application.Features.Queries.Campaign.Request;
using Gise.Notification.Application.Features.Queries.Campaign.Response;
using Gise.Notification.Application.Interfaces;
using Gise.Notification.Application.UnitOfWorks;
using MediatR;

namespace Gise.Notification.Application.Features.Handlers.Campaign.QueryHandlers;

public sealed class GetCampaignSubscriptionQueryHandler : IRequestHandler<GetCampaignSubscriptionQuery, GetCampaignSubscriptionResponse>
{
    private readonly ICampaignSubscriberRepository _subscriberRepository;
    private readonly IUnitOfWork _unitOfWork;

    public GetCampaignSubscriptionQueryHandler(ICampaignSubscriberRepository subscriberRepository, IUnitOfWork unitOfWork)
    {
        _subscriberRepository = subscriberRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<GetCampaignSubscriptionResponse> Handle(GetCampaignSubscriptionQuery request, CancellationToken cancellationToken)
    {
        var subscriber = await _subscriberRepository.GetByCustomerIdAsync(request.CustomerId, cancellationToken);

        // E-posta değiştiyse kampanya eski adrese gitmesin.
        if (subscriber is not null && request.EmailVerified && request.Email.Length > 0 && subscriber.Email != request.Email)
        {
            subscriber.Email = request.Email;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new GetCampaignSubscriptionResponse { Subscribed = subscriber is { IsSubscribed: true } };
    }
}
