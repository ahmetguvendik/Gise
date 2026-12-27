using FluentValidation;
using Gise.Identity.Application.Features.Commands.User.Request;

namespace Gise.Identity.Application.Validators;

public sealed class DisableUserCommandValidator : AbstractValidator<DisableUserCommand>
{
    public DisableUserCommandValidator()
    {
        RuleFor(x => x.UserId).KeycloakUserId();

        // UsersPage formuyla aynı sayılar; boşken yalnızca "yazılmalıdır" çıkar.
        RuleFor(x => x.Reason)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Devre dışı bırakma sebebi yazılmalıdır.")
            .MinimumLength(10).WithMessage("Sebep en az 10 karakter olmalıdır.")
            .MaximumLength(100).WithMessage("Sebep en fazla 100 karakter olabilir.");
    }
}
