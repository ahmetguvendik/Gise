using FluentValidation;
using Gise.Catalog.Application.Features.Commands.Venue.Request;

namespace Gise.Catalog.Application.Validators;

public sealed class CreateVenueCommandValidator : AbstractValidator<CreateVenueCommand>
{
    public CreateVenueCommandValidator()
    {
        // İlk hatada dur: null listede Must patlamasın.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Mekân adı gereklidir.")
            .MaximumLength(200).WithMessage("Mekân adı en fazla 200 karakter olabilir.");

        RuleFor(x => x.City)
            .NotEmpty().WithMessage("Şehir gereklidir.")
            .MaximumLength(100).WithMessage("Şehir en fazla 100 karakter olabilir.");

        RuleFor(x => x.Type).IsInEnum().WithMessage("Geçersiz mekân tipi.");

        RuleFor(x => x.Sections).ValidVenueLayout();

        // Her bölümün hatası görünsün.
        RuleForEach(x => x.Sections).Cascade(CascadeMode.Continue).SetValidator(new VenueSectionInputValidator());
    }
}
