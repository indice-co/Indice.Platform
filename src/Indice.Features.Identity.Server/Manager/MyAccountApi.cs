using Indice.Features.Identity.Core;
using Indice.Features.Identity.Core.Data.Models;
using Indice.Features.Identity.Server;
using Indice.Features.Identity.Server.Manager;
using Indice.Features.Identity.Server.Manager.Models;
using Indice.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Microsoft.AspNetCore.Routing;

/// <summary>Contains operations for managing a user's account.</summary>
public static class MyAccountApi
{
    /// <summary>Adds Indice Identity Server user account endpoints.</summary>
    /// <param name="routes">Indice Identity Server route builder.</param>
    public static RouteGroupBuilder MapMyAccount(this IdentityServerEndpointRouteBuilder routes) {
        var options = routes.GetEndpointOptions();
        var group = routes.MapGroup($"{options.ApiPrefix}");
        group.WithTags("MyAccount");
        group.WithGroupName("identity");
        var allowedScopes = new[] { options.ApiScope }.FilterOutNulls().ToArray();
        group.RequireAuthorization(builder => builder
            .RequireAuthenticatedUser()
            .AddAuthenticationSchemes(IdentityEndpoints.AuthenticationScheme)
        );
        group.ProducesProblem(StatusCodes.Status500InternalServerError)
             .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Current user endpoints must only be reached by tokens that represent a user (i.e. have a subject claim).
        var myAccount = group.MapGroup("my/account");
        myAccount.RequireAuthorization(builder => builder.RequireClaim(BasicClaimTypes.Subject));

        myAccount.MapPut("email", MyAccountHandlers.UpdateEmail)
             .WithName(nameof(MyAccountHandlers.UpdateEmail))
             .WithSummary("Updates the email of the current user.")
             .WithParameterValidation<UpdateUserEmailRequest>()
             .RequireRateLimiting(RateLimiterPolicies.UpdateEmail)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("email/confirmation", MyAccountHandlers.ConfirmEmail)
             .WithName(nameof(MyAccountHandlers.ConfirmEmail))
             .WithSummary("Confirms the email address of a given user.")
             .WithParameterValidation<ConfirmEmailRequest>()
             .RequireRateLimiting(RateLimiterPolicies.EmailConfirmation)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("phone-number", MyAccountHandlers.UpdatePhoneNumber)
             .WithName(nameof(MyAccountHandlers.UpdatePhoneNumber))
             .WithSummary("Requests a phone number change for the current user.")
             .WithParameterValidation<UpdateUserPhoneNumberRequest>()
             .RequireRateLimiting(RateLimiterPolicies.UpdatePhoneNumber)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("phone-number/confirmation", MyAccountHandlers.ConfirmPhoneNumber)
             .WithName(nameof(MyAccountHandlers.ConfirmPhoneNumber))
             .WithSummary("Confirms the phone number of the user, using the OTP token.")
             .WithParameterValidation<ConfirmPhoneNumberRequest>()
             .RequireRateLimiting(RateLimiterPolicies.PhoneNumberConfirmation)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("email/change", MyAccountHandlers.EmailChange)
             .WithName(nameof(MyAccountHandlers.EmailChange))
             .WithSummary("Request email change for the current user.")
             .WithParameterValidation<ChangeUserEmailRequest>()
             .RequireRateLimiting(RateLimiterPolicies.ChangeEmail)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("email/change-confirmation", MyAccountHandlers.ConfirmEmailChange)
             .WithName(nameof(MyAccountHandlers.ConfirmEmailChange))
             .WithSummary("Confirms the email address change of the current user and saves.")
             .WithParameterValidation<ConfirmEmailChangeRequest>()
             .RequireRateLimiting(RateLimiterPolicies.EmailChangeConfirmation)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("phone-number/change", MyAccountHandlers.PhoneNumberChange)
             .WithName(nameof(MyAccountHandlers.PhoneNumberChange))
             .WithSummary("Requests phone number change for the current user.")
             .WithParameterValidation<ChangeUserPhoneNumberRequest>()
             .RequireRateLimiting(RateLimiterPolicies.ChangePhoneNumber)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("phone-number/change-confirmation", MyAccountHandlers.ConfirmPhoneNumberChange)
             .WithName(nameof(MyAccountHandlers.ConfirmPhoneNumberChange))
             .WithSummary("Confirms the phone number change via OTP for the current user and saves.")
             .WithParameterValidation<ConfirmPhoneNumberChangeRequest>()
             .RequireRateLimiting(RateLimiterPolicies.ChangePhoneNumberConfirmation)
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("block", MyAccountHandlers.BlockAccount)
             .WithName(nameof(MyAccountHandlers.BlockAccount))
             .WithSummary("Blocks a user account.")
             .WithParameterValidation<SetUserBlockRequest>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("username", MyAccountHandlers.UpdateUserName)
             .WithName(nameof(MyAccountHandlers.UpdateUserName))
             .WithSummary("Changes the username for the current user.")
             .WithParameterValidation<UpdateUserNameRequest>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("password", MyAccountHandlers.UpdatePassword)
             .WithName(nameof(MyAccountHandlers.UpdatePassword))
             .WithSummary("Changes the password for the current user, but requires the old password to be present.")
             .WithParameterValidation<ChangePasswordRequest>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        group.MapPost("account/forgot-password", MyAccountHandlers.ForgotPassword)
             .WithName(nameof(MyAccountHandlers.ForgotPassword))
             .WithSummary("Generates a password reset token and sends it to the user via email.")
             .WithParameterValidation<ForgotPasswordRequest>()
             .AllowAnonymous()
             .RequireRateLimiting(RateLimiterPolicies.ForgotPassword);

        group.MapPut("account/forgot-password/confirmation", MyAccountHandlers.ForgotPasswordConfirmation)
             .WithName(nameof(MyAccountHandlers.ForgotPasswordConfirmation))
             .WithSummary("Changes the password of the user confirming the code received during forgot password process.")
             .WithParameterValidation<ForgotPasswordConfirmationRequest>()
             .AllowAnonymous()
             .RequireRateLimiting(RateLimiterPolicies.ForgotPasswordConfirmation);

        myAccount.MapPut("password-expiration-policy", MyAccountHandlers.UpdatePasswordExpirationPolicy)
             .WithName(nameof(MyAccountHandlers.UpdatePasswordExpirationPolicy))
             .WithSummary("Updates the password expiration policy.")
             .WithParameterValidation<UpdatePasswordExpirationPolicyRequest>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("max-devices-count", MyAccountHandlers.UpdateMaxDevicesCount)
             .WithName(nameof(MyAccountHandlers.UpdateMaxDevicesCount))
             .WithSummary("Updates the max devices count.")
             .WithParameterValidation<UpdateMaxDevicesCountRequest>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapGet("claims", MyAccountHandlers.GetClaims)
             .WithName(nameof(MyAccountHandlers.GetClaims))
             .WithSummary("Gets the claims of the user.")
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapGet("grants", MyAccountHandlers.GetConsents)
             .WithName(nameof(MyAccountHandlers.GetConsents))
             .WithSummary("Gets the consents given by the user.")
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapDelete("grants/{clientId}", MyAccountHandlers.RevokeConsents)
             .WithName(nameof(MyAccountHandlers.RevokeConsents))
             .WithSummary("Revokes all a user's consents and grants for a client.")
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapDelete("grants", MyAccountHandlers.RevokeAllConsents)
             .WithName(nameof(MyAccountHandlers.RevokeAllConsents))
             .WithSummary("Revokes all a user's consents and grants for all clients.")
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPost("claims", MyAccountHandlers.AddClaims)
             .WithName(nameof(MyAccountHandlers.AddClaims))
             .WithSummary("Adds the requested claims on the current user's account.")
             .WithParameterValidation<IEnumerable<CreateClaimRequest>>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPatch("claims", MyAccountHandlers.PatchClaims)
             .WithName(nameof(MyAccountHandlers.PatchClaims))
             .WithSummary("Upserts the requested claims on the current user's account.")
             .WithParameterValidation<IEnumerable<CreateClaimRequest>>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapPut("claims/{claimId:int}", MyAccountHandlers.UpdateClaim)
             .WithName(nameof(MyAccountHandlers.UpdateClaim))
             .WithSummary("Updates the specified claim for the current user.")
             .WithParameterValidation<UpdateUserClaimRequest>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        myAccount.MapDelete(string.Empty, MyAccountHandlers.DeleteAccount)
             .WithName(nameof(MyAccountHandlers.DeleteAccount))
             .WithSummary("Permanently deletes current user's account.")
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        group.MapGet("account/password-options", MyAccountHandlers.GetPasswordOptions)
             .WithName(nameof(MyAccountHandlers.GetPasswordOptions))
             .WithSummary("Gets the password options that are applied when the user creates an account.")
             .AllowAnonymous()
             .RequireRateLimiting(RateLimiterPolicies.PasswordOptions);

        group.MapPost("account/username-exists", MyAccountHandlers.CheckUserNameExists)
             .WithName(nameof(MyAccountHandlers.CheckUserNameExists))
             .WithSummary("Checks if a username already exists in the database.")
             .WithParameterValidation<ValidateUserNameRequest>()
             .ProducesProblem(StatusCodes.Status410Gone)
             .AllowAnonymous()
             .RequireRateLimiting(RateLimiterPolicies.UserNameExists);

        group.MapPost("account/validate-password", MyAccountHandlers.ValidatePassword)
             .WithName(nameof(MyAccountHandlers.ValidatePassword))
             .WithSummary($"Validates a user's password against one or more configured {nameof(IPasswordValidator<User>)}.")
             .WithParameterValidation<ValidatePasswordRequest>()
             .AllowAnonymous()
             .RequireRateLimiting(RateLimiterPolicies.ValidatePassword);

        group.MapPost("account/register", MyAccountHandlers.Register)
             .WithName(nameof(MyAccountHandlers.Register))
             .WithSummary("Self-service user registration endpoint.")
             .WithParameterValidation<RegisterRequest>()
             .WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        group.MapGet("account/calling-codes", MyAccountHandlers.GetSupportedCallingCodes)
             .WithName(nameof(MyAccountHandlers.GetSupportedCallingCodes))
             .WithSummary("Retrieves the supported calling codes.")
             .AllowAnonymous()
             .RequireRateLimiting(RateLimiterPolicies.CallingCodes);

        return group;
    }
}
