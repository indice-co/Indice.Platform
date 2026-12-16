using System.Text.RegularExpressions;
using FluentValidation;

namespace Indice.Features.Identity.Server.Manager.Validation;

/// <summary>Validation rules for client redirect and post-logout redirect URIs.</summary>
/// <remarks>
/// Accepts absolute <c>http(s)</c> URLs as well as private-use URI schemes used by native apps (RFC 8252 §7.1), e.g. <c>com.example.app:/callback</c> or <c>my-app://callback</c>.
/// Rejects fragments (RFC 6749 §3.1.2) and schemes that would execute or load content in the identity server origin when rendered as a link (e.g. on the logged out page).
/// </remarks>
internal static class ClientRedirectUriValidation
{
    /// <summary>The error message used when a redirect URI is not valid.</summary>
    public const string ErrorMessage = "'{PropertyValue}' is not a valid redirect URI. Use an absolute URI without a fragment. The javascript, data, vbscript, file and blob schemes are not allowed.";

    private static readonly HashSet<string> DeniedSchemes = new(StringComparer.OrdinalIgnoreCase) { "javascript", "data", "vbscript", "file", "blob" };
    private static readonly Regex SchemePrefix = new(@"^(?<scheme>[a-zA-Z][a-zA-Z0-9+.\-]*):(?<slashes>//?)[^/]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Checks whether the given value is an acceptable client redirect URI.</summary>
    /// <param name="value">The URI to check.</param>
    public static bool IsValid(string? value) {
        if (string.IsNullOrWhiteSpace(value)) {
            return false;
        }
        value = value.Trim();
        // Browsers strip tabs and new lines from URLs, which can be used to smuggle a denied scheme (e.g. "java\tscript:").
        if (value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) || value.Contains('#')) {
            return false;
        }
        // Require "scheme:/" or "scheme://" followed by something, so that values like "localhost:5000/callback" are not mistaken for a scheme.
        var match = SchemePrefix.Match(value);
        if (!match.Success || DeniedSchemes.Contains(match.Groups["scheme"].Value)) {
            return false;
        }
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) {
            return false;
        }
        if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) {
            return match.Groups["slashes"].Value == "//" && !string.IsNullOrEmpty(uri.Host);
        }
        return true;
    }

    /// <summary>Validates that the property is an acceptable client redirect URI. See <see cref="IsValid(string?)"/>.</summary>
    public static IRuleBuilderOptions<T, string?> ClientRedirectUri<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
        ruleBuilder.Must(IsValid).WithMessage(ErrorMessage);
}
