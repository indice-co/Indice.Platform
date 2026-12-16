using System.Security.Claims;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// Tells the master intent router (<see cref="IntentRouterService"/>) the subjects an agent covers at the time of the request, in addition
/// to the static <see cref="Models.AgentInfo.Domains"/> it was registered with: what an agent knows may change with what is ingested.
/// Registered as a keyed service under the name of the agent it describes (see <see cref="AgentsConstants.AgentNames"/>); an agent can
/// have more than one.
/// </summary>
public interface IAgentDomainsProvider
{
    /// <summary>The subjects the agent covers for the request, one short phrase each, as the router shows them.</summary>
    /// <param name="context">The request being routed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyList<string>> GetDomainsAsync(AgentDomainsContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the message of the request is about one of the subjects the agent covers for it; the router does not take a confident
    /// out-of-scope decision of the system-one model for final when it is.
    /// </summary>
    /// <param name="context">The request being routed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<bool> CoversAsync(AgentDomainsContext context, CancellationToken cancellationToken = default);
}

/// <summary>The request the master intent router asks an <see cref="IAgentDomainsProvider"/> about.</summary>
/// <param name="CategoryScope">The category path the conversation is grounded on (<see cref="Models.ChatTopic.Category"/>); <c>null</c> for none.</param>
/// <param name="Message">The latest user message, for a provider that has more subjects than it lists to pick the closest ones.</param>
/// <param name="User">
/// The caller; <c>null</c> when anonymous. The domains may be shown to them (e.g. in an out-of-scope explanation), so a provider lists only
/// what they may see.
/// </param>
public sealed record AgentDomainsContext(string? CategoryScope, string? Message, ClaimsPrincipal? User);
