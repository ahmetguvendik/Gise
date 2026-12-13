using FluentValidation;
using Gise.Catalog.Application.Features.Commands.Event.Request;

namespace Gise.Catalog.Application.Validators;

public sealed class CancelEventCommandValidator : AbstractValidator<CancelEventCommand>
{
    public CancelEventCommandValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("İptal sebebi yazılmalıdır; bilet sahiplerine iletilecek.")
            .MaximumLength(500).WithMessage("İptal sebebi en fazla 500 karakter olabilir.");
    }
}
