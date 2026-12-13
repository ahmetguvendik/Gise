using FluentValidation;
using Gise.Order.Application.Features.Commands.Order.Request;

namespace Gise.Order.Application.Validators;

public sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.EventId).NotEmpty().WithMessage("Etkinlik seçilmelidir.");

        RuleFor(x => x.SeatIds)
            .NotEmpty().WithMessage("En az bir koltuk seçilmelidir.")
            .Must(ids => ids.Count <= 5).WithMessage("Bir siparişte en fazla 5 koltuk olabilir.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Aynı koltuk iki kez seçilemez.");
    }
}
