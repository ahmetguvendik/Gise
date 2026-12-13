using FluentValidation;
using Gise.Catalog.Application.Features.Commands.Event.Request;

namespace Gise.Catalog.Application.Validators;

public sealed class ReturnEventCommandValidator : AbstractValidator<ReturnEventCommand>
{
    public ReturnEventCommandValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Geri gönderme sebebi yazılmalıdır; organizatör neyi düzelteceğini bilmeli.")
            .MaximumLength(500).WithMessage("Sebep en fazla 500 karakter olabilir.");
    }
}
