using System.Security.Claims;
using Indice.Security;

namespace Indice.Features.Agents.Core.Services;

/// <summary>Who may read the private documents of the knowledge base (<see cref="Data.DbDocument.IsPrivate"/>).</summary>
public static class KnowledgeAccess
{
    /// <summary>The <c>idp</c> claim of the guest identities that anonymous chat creation provisions (the <c>urn:indice:guest</c> grant).</summary>
    public const string GuestIdentityProvider = "guest";

    /// <summary>The <c>amr</c> claim of the guest identities.</summary>
    public const string GuestAuthenticationMethod = "urn:indice:guest";

    // The claim types of 'idp' and 'amr' when a host leaves the inbound claim mapping of JWT bearer on.
    private const string MappedIdentityProviderClaimType = "http://schemas.microsoft.com/identity/claims/identityprovider";
    private const string MappedAuthenticationMethodClaimType = "http://schemas.microsoft.com/claims/authnmethodsreferences";

    /// <summary>
    /// Whether <paramref name="user"/> may read private documents: an authenticated user that is not a guest. Anonymous callers and guests
    /// (who are authenticated by a guest token) read the public documents only.
    /// </summary>
    public static bool CanReadPrivate(ClaimsPrincipal? user) {
        if (user?.Identity?.IsAuthenticated != true) {
            return false;
        }
        return !user.HasClaim(BasicClaimTypes.IdentityProvider, GuestIdentityProvider)
            && !user.HasClaim(MappedIdentityProviderClaimType, GuestIdentityProvider)
            && !user.HasClaim("amr", GuestAuthenticationMethod)
            && !user.HasClaim(MappedAuthenticationMethodClaimType, GuestAuthenticationMethod);
    }
}
