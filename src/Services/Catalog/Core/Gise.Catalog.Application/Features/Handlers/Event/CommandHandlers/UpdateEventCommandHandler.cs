using Gise.Catalog.Application.Caching;
using Gise.Catalog.Application.Features.Commands.Event.Request;
using Gise.Catalog.Application.Features.Commands.Event.Response;
using Gise.Catalog.Application.Interfaces;
using Gise.Catalog.Application.UnitOfWorks;
using Gise.Catalog.Domain.Enums;
using Gise.Contracts.Events;
using Gise.Exceptions;
using MediatR;

namespace Gise.Catalog.Application.Features.Handlers.Event.CommandHandlers;

public sealed class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand, UpdateEventResponse>
{
    private readonly IEventRepository _eventRepository;
    private readonly IVenueRepository _venueRepository;
    private readonly IOutboxMessageRepository _outboxMessageRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cache;
    private readonly TimeProvider _timeProvider;

    public UpdateEventCommandHandler(
        IEventRepository eventRepository,
        IVenueRepository venueRepository,
        IOutboxMessageRepository outboxMessageRepository,
        IUnitOfWork unitOfWork, ICacheService cache,
        TimeProvider timeProvider)
    {
        _eventRepository = eventRepository;
        _venueRepository = venueRepository;
        _outboxMessageRepository = outboxMessageRepository;
        _unitOfWork = unitOfWork;
        _cache = cache;
        _timeProvider = timeProvider;
    }

    public async Task<UpdateEventResponse> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var entity = await _eventRepository.GetForUpdateAsync(request.EventId, cancellationToken)
            ?? throw NotFoundException.Event(request.EventId);

        // Taslağı sahibi ve admin, yayındakini yalnızca admin değiştirir; onay bekleyen değişmez.
        if (!request.IsAdmin && entity.OrganizerId != request.UserId)
            throw ForbiddenException.NotEventOwner(entity.Id);

        if (entity.Status == EventStatus.Cancelled)
            throw BusinessException.EventCancelled(entity.Id);

        if (entity.Status == EventStatus.PendingReview)
            throw BusinessException.EventInReview(entity.Id);

        if (entity.Status == EventStatus.Published && !request.IsAdmin)
            throw ForbiddenException.PublishedEventAdminOnly(entity.Id);

        // Yönetici yetkisiyle değişiklik (başkasının etkinliği ya da yayındaki etkinlik) son 5 dakikada 2FA ister.
        if ((entity.OrganizerId != request.UserId || entity.Status == EventStatus.Published) && !request.HasRecentTwoFactor)
            throw ForbiddenException.TwoFactorRequired();

        if (entity.StartsAt <= _timeProvider.GetUtcNow().UtcDateTime)
            throw BusinessException.EventStarted(entity.Id);

        var previousSalesStartsAt = entity.SalesStartsAt;
        var salesStartsAt = request.SalesStartsAt.ToMinuteUtc();
        if (salesStartsAt != previousSalesStartsAt)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            // Yayındaki etkinlikte satış açıldıktan sonra saat değişmez: bilet alınmış, bekleme sırası işlemiştir.
            if (entity.Status == EventStatus.Published && !(previousSalesStartsAt > now))
                throw BusinessException.SalesAlreadyStarted(entity.Id);
            if (salesStartsAt <= now)
                throw BusinessException.SalesStartInPast(entity.Id);
        }

        var previousVenueId = entity.VenueId;

        if (request.VenueId != entity.VenueId)
        {
            // Reservation koltuk stoğunu mekânın koltuklarıyla kurar: yayından sonra mekân değişmez.
            if (entity.Status == EventStatus.Published)
                throw BusinessException.VenueLocked(entity.Id);

            if (!await _venueRepository.ExistsAsync(request.VenueId, cancellationToken))
                throw NotFoundException.Venue(request.VenueId);

            // Fiyatlar eski mekânın bölümlerine bağlıydı; yeni mekân için yeniden girilir.
            entity.PriceCategories.Clear();
            entity.VenueId = request.VenueId;
        }

        var previousTitle = entity.Title;
        var previousStartsAt = entity.StartsAt;
        entity.Title = request.Title.Trim();
        entity.StartsAt = request.StartsAt.UtcDateTime;
        entity.SalesStartsAt = salesStartsAt;

        // Taslağı başka servis bilmiyor; yalnızca yayındaki etkinliğin değişikliği duyurulur.
        if (entity.Status == EventStatus.Published
            && (entity.Title != previousTitle || entity.StartsAt != previousStartsAt || entity.SalesStartsAt != previousSalesStartsAt))
        {
            var venue = await _venueRepository.GetByIdAsync(entity.VenueId, cancellationToken)
                ?? throw NotFoundException.Venue(entity.VenueId);

            await _outboxMessageRepository.AddCatalogEventAsync(entity.Id, new EventUpdated
            {
                EventId = entity.Id,
                VenueId = entity.VenueId,
                Title = entity.Title,
                StartsAt = entity.StartsAt,
                SalesStartsAt = entity.SalesStartsAt,
                VenueName = venue.Name,
                City = venue.City,
                MinPrice = entity.PriceCategories.Min(p => p.Price),
                PreviousStartsAt = previousStartsAt
            }, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Değişen veri önbellekte eski kalmasın (Telgraf gibi: kaydettikten sonra anahtar silinir).
        await _cache.RemoveAsync(CacheKeys.ForEvent(request.EventId), cancellationToken);

        // Taslak başka bir mekâna taşındıysa iki mekânın "etkinliği var" (HasEvents) bilgisi de değişti.
        if (previousVenueId != entity.VenueId)
            await _cache.RemoveAsync(CacheKeys.ForVenue(previousVenueId).Concat(CacheKeys.ForVenue(entity.VenueId)).ToArray(), cancellationToken);

        return new UpdateEventResponse
        {
            Id = entity.Id,
            Title = entity.Title,
            VenueId = entity.VenueId,
            StartsAt = entity.StartsAt,
            Status = entity.Status.ToString()
        };
    }
}
