using Indice.Features.Identity.UI.ViewComponents;
using Microsoft.AspNetCore.Html;

namespace Indice.Features.Identity.UI.Models;

/// <summary>The kind of account reminder shown in the account menu.</summary>
public enum AccountReminderKind
{
    /// <summary>The password expires soon.</summary>
    PasswordExpiring,
    /// <summary>The email address is not verified.</summary>
    EmailNotVerified,
    /// <summary>The phone number is not verified.</summary>
    PhoneNotVerified,
    /// <summary>Two-factor authentication is off.</summary>
    TwoFactorOff
}

/// <summary>View model for the <see cref="AccountReminderViewComponent"/>.</summary>
public class AccountReminderViewModel
{
    /// <summary>Creates a new instance of <see cref="AccountReminderViewModel"/> class.</summary>
    /// <param name="kind">The kind of reminder.</param>
    /// <param name="key">Identifies the reminder when the user dismisses it. Change the key to show a dismissed reminder again.</param>
    /// <param name="message">The reminder text.</param>
    /// <param name="actionText">The text of the action link.</param>
    /// <param name="actionPage">The Razor page the action link points to.</param>
    public AccountReminderViewModel(AccountReminderKind kind, string key, IHtmlContent message, IHtmlContent actionText, string actionPage) {
        Kind = kind;
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Message = message ?? throw new ArgumentNullException(nameof(message));
        ActionText = actionText ?? throw new ArgumentNullException(nameof(actionText));
        ActionPage = actionPage ?? throw new ArgumentNullException(nameof(actionPage));
    }

    /// <summary>The kind of reminder.</summary>
    public AccountReminderKind Kind { get; }
    /// <summary>Identifies the reminder when the user dismisses it.</summary>
    public string Key { get; }
    /// <summary>The reminder text.</summary>
    public IHtmlContent Message { get; }
    /// <summary>The text of the action link.</summary>
    public IHtmlContent ActionText { get; }
    /// <summary>The Razor page the action link points to.</summary>
    public string ActionPage { get; }
}
