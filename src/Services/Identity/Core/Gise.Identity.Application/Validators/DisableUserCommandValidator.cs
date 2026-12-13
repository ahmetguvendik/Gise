using FluentValidation;
using Gise.Identity.Application.Features.Commands.User.Request;

namespace Gise.Identity.Application.Validators;

public sealed class DisableUserCommandValidator : AbstractValidator<DisableUserCommand>
{
    public DisableUserCommandValidator()
    {
        RuleFor(x => x.UserId).KeycloakUserId();

        // Sebep zorunlu, 10-100 karakter (ön yüzdeki UsersPage formuyla aynı sayılar). Boşken yalnızca "yazılmalıdır" çıksın,
        // uzunluk mesajları da eklenmesin.
        RuleFor(x => x.Reason)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Devre dışı bırakma sebebi yazılmalıdır.")
            .MinimumLength(10).WithMessage("Sebep en az 10 karakter olmalıdır.")
            .MaximumLength(100).WithMessage("Sebep en fazla 100 karakter olabilir.");
    }
}
