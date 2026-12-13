using FluentValidation;
using Gise.Catalog.Application.Features.Commands.Venue.Request;

namespace Gise.Catalog.Application.Validators;

public sealed class UpdateVenueCommandValidator : AbstractValidator<UpdateVenueCommand>
{
    public UpdateVenueCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Mekân adı gereklidir.")
            .MaximumLength(200).WithMessage("Mekân adı en fazla 200 karakter olabilir.");

        RuleFor(x => x.City)
            .NotEmpty().WithMessage("Şehir gereklidir.")
            .MaximumLength(100).WithMessage("Şehir en fazla 100 karakter olabilir.");
    }
}
