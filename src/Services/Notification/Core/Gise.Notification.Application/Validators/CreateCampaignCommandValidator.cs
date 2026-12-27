using FluentValidation;
using Gise.Notification.Application.Features.Commands.Campaign.Request;

namespace Gise.Notification.Application.Validators;

public sealed class CreateCampaignCommandValidator : AbstractValidator<CreateCampaignCommand>
{
    public CreateCampaignCommandValidator()
    {
        // CampaignsPage formuyla aynı sayılar.
        RuleFor(x => x.Title)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Başlık yazılmalıdır.")
            .MaximumLength(150).WithMessage("Başlık en fazla 150 karakter olabilir.")
            // Başlık e-postanın konusu olur; konu satır sonu kabul etmez.
            .Must(title => title.IndexOfAny(['\r', '\n']) < 0).WithMessage("Başlık tek satır olmalıdır.");

        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Açıklama yazılmalıdır.")
            .MaximumLength(5000).WithMessage("Açıklama en fazla 5000 karakter olabilir.");
    }
}
