using FluentValidation;
using PrintLib.Application.Users;

namespace PrintLib.Application.Auth;

public static class PasswordRules
{
    public const int MinimumLength = 10;
    public const int MaximumLength = 128;

    public static IRuleBuilderOptions<T, string> NewPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Length(MinimumLength, MaximumLength)
            .WithMessage($"Das Passwort braucht {MinimumLength} bis {MaximumLength} Zeichen.")
            .WithErrorCode("passwordLength").WithState(_ => new { min = MinimumLength, max = MaximumLength });

    public static IRuleBuilderOptions<T, string> Email<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(254).EmailAddress().WithMessage("Bitte eine gültige E-Mail-Adresse angeben.").WithErrorCode("emailInvalid");
}

public sealed class RegisterValidator : AbstractValidator<RegisterRequest>
{
    public RegisterValidator()
    {
        RuleFor(r => r.Email).Email();
        RuleFor(r => r.Password).NewPassword();
    }
}

public sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordValidator()
    {
        RuleFor(r => r.Email).Email();
        RuleFor(r => r.Token).NotEmpty();
        RuleFor(r => r.Password).NewPassword();
    }
}

public sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty();
        RuleFor(r => r.NewPassword).NewPassword();
    }
}

public sealed class CreateUserValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserValidator()
    {
        RuleFor(r => r.Email).Email();
        RuleFor(r => r.Password).NewPassword();
    }
}

public sealed class SetPasswordValidator : AbstractValidator<SetPasswordRequest>
{
    public SetPasswordValidator() => RuleFor(r => r.Password).NewPassword();
}
