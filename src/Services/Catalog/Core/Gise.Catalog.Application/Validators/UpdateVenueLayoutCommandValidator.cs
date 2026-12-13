using FluentValidation;
using Gise.Catalog.Application.Features.Commands.Venue.Request;

namespace Gise.Catalog.Application.Validators;

public sealed class UpdateVenueLayoutCommandValidator : AbstractValidator<UpdateVenueLayoutCommand>
{
    public UpdateVenueLayoutCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Type).IsInEnum().WithMessage("Geçersiz mekân tipi.");

        RuleFor(x => x.Sections).ValidVenueLayout();

        // Koleksiyonda Stop "ilk hatalı elemanda dur" demek; her bölümün hatası görünsün.
        RuleForEach(x => x.Sections).Cascade(CascadeMode.Continue).SetValidator(new VenueSectionInputValidator());
    }
}
