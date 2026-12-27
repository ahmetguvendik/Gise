using FluentValidation;
using Gise.Notification.Application.Features.Queries.Campaign.Request;

namespace Gise.Notification.Application.Validators;

public sealed class GetCampaignsQueryValidator : AbstractValidator<GetCampaignsQuery>
{
    public GetCampaignsQueryValidator()
    {
        RuleFor(x => x.Page)
            .InclusiveBetween(1, 10_000)
            .WithMessage("Sayfa 1 ile 10.000 arasında olmalı.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithMessage("Sayfa boyutu 1 ile 50 arasında olmalı.");
    }
}
