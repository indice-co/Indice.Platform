using FluentValidation;
using Indice.Features.Identity.Server.Manager.Models;

namespace Indice.Features.Identity.Server.Manager.Validation;

/// <summary>Validates the <see cref="UpdateClientUrls"/> model.</summary>
public class UpdateClientUrlsValidator : AbstractValidator<UpdateClientUrls>
{
    /// <summary>Constructor that configures the rules.</summary>
    public UpdateClientUrlsValidator() {
        RuleForEach(x => x.RedirectUris).ClientRedirectUri();
        RuleForEach(x => x.PostLogoutRedirectUris).ClientRedirectUri();
    }
}
