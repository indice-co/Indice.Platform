namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// Tells the master intent router (<see cref="IntentRouterService"/>) the subjects an agent covers at the time of the request, in addition
/// to the static <see cref="Models.AgentInfo.Domains"/> it was registered with: what an agent knows may change with what is ingested.
/// Registered as a keyed service under the name of the agent it describes (see <see cref="AgentsConstants.AgentNames"/>); an agent can
/// have more than one.
/// </summary>
public interface IAgentDomainsProvider
{
    /// <summary>The subjects the agent covers within <paramref name="categoryScope"/>, one short phrase each, as the router shows them.</summary>
    /// <param name="categoryScope">The category path the conversation is grounded on (<see cref="Models.ChatTopic.Category"/>); <c>null</c> for none.</param>
    /// <param name="message">The latest user message, for a provider that has more subjects than it lists to pick the closest ones.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyList<string>> GetDomainsAsync(string? categoryScope, string? message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether <paramref name="message"/> is about one of the subjects the agent covers within <paramref name="categoryScope"/>; the router
    /// does not take a confident out-of-scope decision of the system-one model for final when it is.
    /// </summary>
    /// <param name="categoryScope">The category path the conversation is grounded on; <c>null</c> for none.</param>
    /// <param name="message">The latest user message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<bool> CoversAsync(string? categoryScope, string message, CancellationToken cancellationToken = default);
}
