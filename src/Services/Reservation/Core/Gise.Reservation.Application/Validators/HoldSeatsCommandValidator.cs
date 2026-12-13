using FluentValidation;
using Gise.Reservation.Application.Features.Commands.SeatHold.Request;

namespace Gise.Reservation.Application.Validators;

public sealed class HoldSeatsCommandValidator : AbstractValidator<HoldSeatsCommand>
{
    public HoldSeatsCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Sipariş belirtilmelidir.");
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik seçilmelidir.");

        RuleFor(x => x.SeatIds)
            .NotEmpty().WithMessage("En az bir koltuk seçilmelidir.")
            .Must(ids => ids.Count <= 5).WithMessage("Bir seferde en fazla 5 koltuk tutulabilir.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Aynı koltuk iki kez seçilemez.");
    }
}
