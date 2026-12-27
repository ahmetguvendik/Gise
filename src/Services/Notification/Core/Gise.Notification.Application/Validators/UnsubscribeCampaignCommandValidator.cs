using FluentValidation;
using Gise.Notification.Application.Features.Commands.Campaign.Request;

namespace Gise.Notification.Application.Validators;

public sealed class UnsubscribeCampaignCommandValidator : AbstractValidator<UnsubscribeCampaignCommand>
{
    public UnsubscribeCampaignCommandValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage("Abonelik kodu eksik.")
            .MaximumLength(64).WithMessage("Abonelik kodu geçersiz.");
    }
}
