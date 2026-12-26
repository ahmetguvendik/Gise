using FluentValidation;
using Gise.Catalog.Application.Features.Commands.Event.Request;

namespace Gise.Catalog.Application.Validators;

public sealed class CreateEventCommandValidator : AbstractValidator<CreateEventCommand>
{
    public CreateEventCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Etkinlik adı gereklidir.")
            .MaximumLength(200).WithMessage("Etkinlik adı en fazla 200 karakter olabilir.");

        RuleFor(x => x.VenueId)
            .NotEmpty().WithMessage("Mekân seçilmelidir.");

        RuleFor(x => x.StartsAt)
            .Must(startsAt => startsAt > timeProvider.GetUtcNow())
            .WithMessage("Etkinlik tarihi gelecekte olmalıdır.");

        RuleFor(x => x.SalesStartsAt)
            .Must(salesStartsAt => salesStartsAt > timeProvider.GetUtcNow())
            .WithMessage("Satış başlangıcı gelecekte olmalıdır.")
            .When(x => x.SalesStartsAt is not null);

        RuleFor(x => x.SalesStartsAt)
            .Must((command, salesStartsAt) => salesStartsAt < command.StartsAt)
            .WithMessage("Satış başlangıcı etkinlik tarihinden önce olmalıdır.")
            .When(x => x.SalesStartsAt is not null);
    }
}
