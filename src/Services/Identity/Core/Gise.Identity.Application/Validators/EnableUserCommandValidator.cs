using FluentValidation;
using Gise.Identity.Application.Features.Commands.User.Request;

namespace Gise.Identity.Application.Validators;

public sealed class EnableUserCommandValidator : AbstractValidator<EnableUserCommand>
{
    public EnableUserCommandValidator()
    {
        RuleFor(x => x.UserId).KeycloakUserId();
    }
}
