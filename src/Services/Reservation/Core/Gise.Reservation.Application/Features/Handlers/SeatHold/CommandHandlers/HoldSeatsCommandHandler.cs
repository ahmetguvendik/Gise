using Gise.Reservation.Application.Features.Commands.SeatHold.Request;
using Gise.Reservation.Application.Features.Commands.SeatHold.Response;
using Gise.Reservation.Application.Interfaces;
using Gise.Reservation.Application.SalesQueue;
using Gise.Reservation.Application.UnitOfWorks;
using Gise.Reservation.Domain.Enums;
using Gise.Contracts.Realtime;
using Gise.Exceptions;
using MediatR;
using Microsoft.Extensions.Configuration;

namespace Gise.Reservation.Application.Features.Handlers.SeatHold.CommandHandlers;

public sealed class HoldSeatsCommandHandler : IRequestHandler<HoldSeatsCommand, HoldSeatsResponse>
{
    private readonly IEventStockRepository _eventStockRepository;
    private readonly ISeatHoldRepository _seatHoldRepository;
    private readonly ISeatLockService _seatLockService;
    private readonly ISalesQueue _salesQueue;
    private readonly ISeatUpdatePublisher _seatUpdatePublisher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _holdDuration;
    private readonly int _maxSeatsPerCustomer;
    private readonly TimeSpan _unpaidHoldQuota;
    private readonly int _admitPerMinute;

    public HoldSeatsCommandHandler(
        IEventStockRepository eventStockRepository,
        ISeatHoldRepository seatHoldRepository,
        ISeatLockService seatLockService,
        ISalesQueue salesQueue,
        ISeatUpdatePublisher seatUpdatePublisher,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IConfiguration configuration)
    {
        _seatUpdatePublisher = seatUpdatePublisher;
        _eventStockRepository = eventStockRepository;
        _seatHoldRepository = seatHoldRepository;
        _seatLockService = seatLockService;
        _salesQueue = salesQueue;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        var rules = configuration.GetRequiredSection("ReservationRules");
        _holdDuration = TimeSpan.FromMinutes(rules.GetValue<int>("HoldMinutes"));
        _maxSeatsPerCustomer = rules.GetValue<int>("MaxSeatsPerCustomer");
        _unpaidHoldQuota = TimeSpan.FromMinutes(rules.GetValue<int>("UnpaidHoldMinutesPerDay"));
        _admitPerMinute = rules.GetValue<int>("QueueAdmitPerMinute");
    }

    public async Task<HoldSeatsResponse> Handle(HoldSeatsCommand request, CancellationToken cancellationToken)
    {
        // Aynı sipariş için komut ikinci kez gelirse (yeniden teslim) var olan tutma döner. Sipariş bu arada kapandıysa
        // (ReleaseSeats bu komuttan önce işlendiyse) koltuklar tutulmaz.
        var existing = await _seatHoldRepository.GetByOrderIdAsync(request.OrderId, cancellationToken);
        if (existing is not null)
        {
            if (existing.Status != HoldStatus.Active)
                throw BusinessException.HoldOrderClosed(request.OrderId);

            return await ToResponseAsync(existing, cancellationToken);
        }

        var stock = await _eventStockRepository.GetByIdAsync(request.EventId, cancellationToken)
            ?? throw NotFoundException.EventStock(request.EventId);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (stock.CancelledAt is not null || stock.StartsAt <= now)
            throw BusinessException.EventNotOnSale(stock.Id);

        // Satış saati olan etkinlik: saatten önce koltuk tutulmaz; sonrasında müşterinin bekleme sırası gelmiş olmalı.
        if (stock.SalesStartsAt is { } salesStartsAt)
        {
            if (now < salesStartsAt)
                throw BusinessException.SalesNotStarted(stock.Id);

            var rank = await _salesQueue.GetRankAsync(stock.Id, request.CustomerId);
            if (rank is null || rank >= SalesQueueAdmission.AdmittedCount(_admitPerMinute, salesStartsAt, now))
                throw BusinessException.NotAdmitted(stock.Id);
        }

        var seats = await _eventStockRepository.GetSeatsAsync(stock.Id, request.SeatIds, cancellationToken);
        if (seats.Count != request.SeatIds.Count)
            throw BusinessException.SeatsNotInEvent(request.SeatIds.Except(seats.Select(s => s.SeatId)));

        // Satılmış koltuk kalıcı olarak doludur; Redis'e sormaya gerek yok.
        if (seats.Any(s => s.Status == SeatStatus.Sold))
            throw ConflictException.SeatsUnavailable();

        var hold = new Domain.Entities.SeatHold
        {
            OrderId = request.OrderId,
            EventId = stock.Id,
            CustomerId = request.CustomerId,
            SeatIds = request.SeatIds,
            ExpiresAt = now.Add(_holdDuration)
        };

        // Asıl yarış burada çözülür: aynı koltuğa aynı anda gelen isteklerden yalnızca biri kilidi alır. Kilidin değeri
        // siparişin ID'si: kayıt yazılamadan kalan kilit, komut yeniden gelince aynı siparişin sayılır.
        var result = await _seatLockService.TryLockAsync(stock.Id, request.CustomerId, request.SeatIds, request.OrderId, _holdDuration);
        if (result == SeatLockResult.SeatTaken)
            throw ConflictException.SeatsUnavailable();
        if (result == SeatLockResult.UserAlreadyHolding)
            throw ConflictException.HoldAlreadyActive(stock.Id);

        try
        {
            // Kilit alındıktan sonra sayılır: müşterinin aynı anda tek tutması olabildiği için sayımla kayıt arasına
            // ikinci bir tutma giremez.
            await EnsureCustomerLimitsAsync(request, now, cancellationToken);

            await _seatHoldRepository.AddAsync(hold, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Sınır aşıldıysa ya da kayıt yazılamadıysa kilit de kaldırılır; koltuklar süre dolana kadar boşuna kilitli kalmasın.
            await _seatLockService.ReleaseAsync(stock.Id, request.CustomerId, request.SeatIds, request.OrderId);
            throw;
        }

        // Haritaya bakan herkes koltukları "sepette" görür.
        await _seatUpdatePublisher.PublishAsync(stock.Id, request.SeatIds, SeatState.Held);

        return ToResponse(hold, seats);
    }

    // Hesap başına sınırlar (bkz. tasarım 5.1): toplu alımı ve ödemeden koltuk bekletmeyi keser.
    private async Task EnsureCustomerLimitsAsync(HoldSeatsCommand request, DateTime now, CancellationToken cancellationToken)
    {
        var holds = await _seatHoldRepository.GetByCustomerAsync(request.EventId, request.CustomerId, now.AddHours(-24), cancellationToken);

        // Satılmış ya da süresi henüz dolmamış tutmaların koltukları; bırakılanlar ve süresi dolanlar sayılmaz. Süresi
        // dolan kayıt, bırakma komutu gelene kadar (ya da komut kaybolursa hep) "Active" kalır.
        bool Owned(Domain.Entities.SeatHold h) => h.Status == HoldStatus.Confirmed || (h.Status == HoldStatus.Active && h.ExpiresAt > now);

        var owned = holds.Where(Owned).Sum(h => h.SeatIds.Count);
        if (owned + request.SeatIds.Count > _maxSeatsPerCustomer)
            throw BusinessException.CustomerSeatLimit(request.EventId, _maxSeatsPerCustomer, owned);

        // Gerisi son 24 saatte açılıp satışa dönmeyen tutmalar: koltukları toplam ne kadar beklettikleri. Yeni tutma en
        // fazla bir tutma süresi ekleyeceği için kota aşılmaz. Parası iade edilen tutma da buraya girer (sebep saklanmıyor).
        var unpaid = TimeSpan.FromTicks(holds.Where(h => !Owned(h)).Sum(h => HeldFor(h).Ticks));
        if (unpaid + _holdDuration > _unpaidHoldQuota)
            throw BusinessException.UnpaidHoldQuota(request.EventId, (int)_unpaidHoldQuota.TotalMinutes);
    }

    // Tutmanın koltukları beklettiği süre: bırakıldığı ana ya da süresinin dolduğu ana kadar (hangisi önceyse). Koltuk
    // tutulamadan yazılan "bırakıldı" kaydında sıfırdır.
    private static TimeSpan HeldFor(Domain.Entities.SeatHold hold)
    {
        var until = hold.UpdatedAt is { } releasedAt && releasedAt < hold.ExpiresAt ? releasedAt : hold.ExpiresAt;
        return until > hold.CreatedAt ? until - hold.CreatedAt : TimeSpan.Zero;
    }

    private async Task<HoldSeatsResponse> ToResponseAsync(Domain.Entities.SeatHold hold, CancellationToken cancellationToken)
        => ToResponse(hold, await _eventStockRepository.GetSeatsAsync(hold.EventId, hold.SeatIds, cancellationToken));

    private static HoldSeatsResponse ToResponse(Domain.Entities.SeatHold hold, IReadOnlyList<Domain.Entities.EventSeat> seats)
        => new()
        {
            HoldId = hold.Id,
            EventId = hold.EventId,
            ExpiresAt = hold.ExpiresAt,
            TotalPrice = seats.Sum(s => s.Price),
            Seats = seats
                .OrderBy(s => s.SectionName)
                .ThenBy(s => s.Row.Length)
                .ThenBy(s => s.Row)
                .ThenBy(s => s.Number)
                .Select(s => new HeldSeatResponse
                {
                    SeatId = s.SeatId,
                    SectionName = s.SectionName,
                    Row = s.Row,
                    Number = s.Number,
                    Price = s.Price
                })
                .ToList()
        };
}
