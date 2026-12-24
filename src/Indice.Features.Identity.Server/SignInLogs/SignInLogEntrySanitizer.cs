using Indice.Features.Identity.SignInLogs.Models;

namespace Indice.Features.Identity.Server.SignInLogs;

/// <summary>Removes from a sign in log entry the values that the user it belongs to must not read back.</summary>
internal static class SignInLogEntrySanitizer
{
    /// <summary>The value that replaces the registration id of a user device. The id is a <see cref="Guid"/>, so the mask is the empty one.</summary>
    public static readonly Guid MaskedRegistrationId = Guid.Empty;

    /// <summary>Masks the registration id of the user device. The id identifies the device in the 'device_authentication' grant, so an access token of the user must not be enough to read it.</summary>
    /// <param name="logEntry">The sign in log entry to sanitize.</param>
    public static SignInLogEntry SanitizeForSubject(this SignInLogEntry logEntry) {
        if (logEntry.ExtraData?.UserDevice is { } userDevice) {
            userDevice.Id = MaskedRegistrationId;
        }
        return logEntry;
    }
}
