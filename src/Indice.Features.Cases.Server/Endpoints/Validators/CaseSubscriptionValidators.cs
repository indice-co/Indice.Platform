using FluentValidation;
using Indice.Features.Cases.Core.Models.Requests;

namespace Indice.Features.Cases.Server.Endpoints.Validators;

/// <summary>
/// Validator for <see cref="UpdateCaseSubscriptionRequest"/>.
/// </summary>
public class UpdateCaseSubscriptionRequestValidator : AbstractValidator<UpdateCaseSubscriptionRequest>
{
    /// <inheritdoc/>
    public UpdateCaseSubscriptionRequestValidator() {
        // An empty request must not subscribe anyone.
        RuleFor(x => x.IsMuted).NotNull();
    }
}
