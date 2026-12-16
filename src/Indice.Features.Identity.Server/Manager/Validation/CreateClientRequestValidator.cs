using FluentValidation;
using Indice.Features.Identity.Server.Manager.Models;

namespace Indice.Features.Identity.Server.Manager.Validation;

/// <summary>Validates the <see cref="CreateClientRequest"/> model.</summary>
public class CreateClientRequestValidator : AbstractValidator<CreateClientRequest>
{
    /// <summary>Constructor that configures the rules.</summary>
    public CreateClientRequestValidator() {
        RuleFor(x => x.RedirectUri).ClientRedirectUri().When(x => !string.IsNullOrWhiteSpace(x.RedirectUri));
        RuleFor(x => x.PostLogoutRedirectUri).ClientRedirectUri().When(x => !string.IsNullOrWhiteSpace(x.PostLogoutRedirectUri));
    }
}
