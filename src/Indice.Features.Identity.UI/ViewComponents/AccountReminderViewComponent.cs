using System.Globalization;
using Indice.Features.Identity.Core;
using Indice.Features.Identity.Core.Data.Models;
using Indice.Features.Identity.UI.Models;
using Indice.Features.Identity.UI.Pages;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Indice.Features.Identity.UI.ViewComponents;

/// <summary>
/// Renders at most one account reminder in the account menu: an expiring password, an unverified email or phone number,
/// or two-factor authentication that is off, in that order. Renders nothing when the account needs no attention.
/// </summary>
[ViewComponent(Name = "AccountReminder")]
public class AccountReminderViewComponent : ViewComponent
{
    /// <summary>Constructs the account reminder view component.</summary>
    /// <param name="userManager">Provides the APIs for managing users and their related data in a persistence store.</param>
    /// <param name="identityUiOptions">Configuration options for Identity UI.</param>
    /// <param name="localizer">The Identity UI localizer.</param>
    public AccountReminderViewComponent(ExtendedUserManager<User> userManager, IOptions<IdentityUIOptions> identityUiOptions, IdentityUILocalizer localizer) {
        UserManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        IdentityUIOptions = identityUiOptions?.Value ?? throw new ArgumentNullException(nameof(identityUiOptions));
        Localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
    }

    /// <summary>Provides the APIs for managing users and their related data in a persistence store.</summary>
    protected ExtendedUserManager<User> UserManager { get; }
    /// <summary>Configuration options for Identity UI.</summary>
    protected IdentityUIOptions IdentityUIOptions { get; }
    /// <summary>The Identity UI localizer.</summary>
    protected IdentityUILocalizer Localizer { get; }
    /// <summary>How long before the password expires the reminder starts to show. Defaults to 14 days.</summary>
    protected virtual TimeSpan PasswordExpiringWindow => TimeSpan.FromDays(14);

    /// <summary>Renders the account reminder.</summary>
    /// <param name="user">The signed-in user, when the caller has already loaded it.</param>
    public async Task<IViewComponentResult> InvokeAsync(User? user = null) {
        user ??= await UserManager.GetUserAsync(UserClaimsPrincipal);
        var reminder = user is null ? null : await FindReminderAsync(user);
        return reminder is null ? Content(string.Empty) : View(reminder);
    }

    /// <summary>Finds the most important reminder for the user, or null when there is none.</summary>
    /// <param name="user">The signed-in user.</param>
    protected virtual async Task<AccountReminderViewModel?> FindReminderAsync(User user) {
        var now = DateTimeOffset.UtcNow;
        if (user.PasswordExpirationDate is { } expiresAt && expiresAt > now && expiresAt - now <= PasswordExpiringWindow && await UserManager.HasPasswordAsync(user)) {
            return new AccountReminderViewModel(
                AccountReminderKind.PasswordExpiring,
                // The date is part of the key so a dismissed reminder shows again for the next expiration.
                $"password-expiring:{expiresAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
                Localizer.Account_Reminder_PasswordExpiring(expiresAt.ToLocalTime().ToString("d")),
                Localizer.Account_Reminder_PasswordExpiringAction,
                "/ChangePassword");
        }
        if (!IdentityUIOptions.DisableEmailEdit && !string.IsNullOrWhiteSpace(user.Email) && !await UserManager.IsEmailConfirmedAsync(user)) {
            return new AccountReminderViewModel(
                AccountReminderKind.EmailNotVerified,
                "email-not-verified",
                Localizer.Account_Reminder_EmailNotVerified,
                Localizer.Account_Reminder_EmailNotVerifiedAction,
                "/ChangeEmail");
        }
        if (!IdentityUIOptions.DisablePhoneEdit && !string.IsNullOrWhiteSpace(user.PhoneNumber) && !await UserManager.IsPhoneNumberConfirmedAsync(user)) {
            return new AccountReminderViewModel(
                AccountReminderKind.PhoneNotVerified,
                "phone-not-verified",
                Localizer.Account_Reminder_PhoneNotVerified,
                Localizer.Account_Reminder_PhoneNotVerifiedAction,
                "/ChangePhone");
        }
        if (!IdentityUIOptions.DisableMfaEdit && !await UserManager.GetTwoFactorEnabledAsync(user)) {
            var provider = HttpContext.RequestServices.GetService<IAuthenticationMethodProvider>();
            if (provider is not null && (await ManageMfaMethods.GetManageableMethodsAsync(provider)).Length > 0) {
                return new AccountReminderViewModel(
                    AccountReminderKind.TwoFactorOff,
                    "two-factor-off",
                    Localizer.Account_Reminder_TwoFactorOff,
                    Localizer.Account_Reminder_TwoFactorOffAction,
                    "/ManageMfa");
            }
        }
        return null;
    }
}
