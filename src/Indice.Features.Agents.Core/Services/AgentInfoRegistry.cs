using Indice.Features.Agents.Core.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// Registry of the agents available for routing and discovery. It is populated from the
/// <see cref="AgentInfo"/> metadata registered in DI alongside each agent workflow, so a newly registered
/// agent becomes routable and discoverable without this type having to change.
/// </summary>
public class AgentInfoRegistry
{
    private readonly IReadOnlyList<AgentInfo> _agents;
    private readonly Dictionary<string, List<AgentCapability>> _tools = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a new <see cref="AgentInfoRegistry"/>.</summary>
    /// <param name="agents">The agent metadata registered in DI — one <see cref="AgentInfo"/> per registered agent.</param>
    public AgentInfoRegistry(IEnumerable<AgentInfo> agents) {
        ArgumentNullException.ThrowIfNull(agents);
        _agents = agents.ToList();
    }

    /// <summary>
    /// Creates a new <see cref="AgentInfoRegistry"/> that also advertises the tools given to each agent: every
    /// <see cref="AITool"/> registered under an agent's name as its service key is added to that agent's
    /// capabilities, so the router and the discovery endpoint know about it without the agent's metadata changing.
    /// </summary>
    /// <param name="agents">The agent metadata registered in DI — one <see cref="AgentInfo"/> per registered agent.</param>
    /// <param name="serviceProvider">The service provider the keyed tools are resolved from.</param>
    public AgentInfoRegistry(IEnumerable<AgentInfo> agents, IServiceProvider serviceProvider) {
        ArgumentNullException.ThrowIfNull(agents);
        ArgumentNullException.ThrowIfNull(serviceProvider);
        _agents = agents.Select(agent => {
            var tools = serviceProvider.GetKeyedServices<AITool>(agent.Name).Select(tool => new AgentCapability(tool.Name, tool.Description)).ToList();
            if (tools.Count == 0) {
                return agent;
            }
            _tools[agent.Name] = tools;
            return agent with { Capabilities = [.. agent.Capabilities ?? [], .. tools] };
        }).ToList();
    }

    /// <summary>All registered agents, including the meta <c>auto</c> router entry. Used by the discovery endpoint.</summary>
    public IReadOnlyList<AgentInfo> All() => _agents;

    /// <summary>
    /// The agents the master router may hand a request to: every registered agent except the meta
    /// <c>auto</c> router itself, which must never route to itself.
    /// </summary>
    public IReadOnlyList<AgentInfo> RoutableTargets() =>
        _agents.Where(agent => !string.Equals(agent.Name, AgentsConstants.AgentNames.Auto, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>Finds a registered agent by name (case-insensitive), or <c>null</c> when none matches.</summary>
    /// <param name="name">The agent name to look up.</param>
    public AgentInfo? Find(string name) =>
        _agents.FirstOrDefault(agent => string.Equals(agent.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// One conversation starter per routable agent other than <paramref name="exceptAgent"/>, in the order the agents were registered: the
    /// first in <paramref name="language"/>, otherwise the first of no language, otherwise the first one. Agents without starters are skipped.
    /// </summary>
    /// <param name="language">The language of the conversation (e.g. <c>el</c> or <c>el-GR</c>), or <c>null</c>.</param>
    /// <param name="exceptAgent">The agent asking, whose own starters are left out.</param>
    public IReadOnlyList<string> GetStarters(string? language, string? exceptAgent = null) {
        var primary = LanguageCode.GetPrimary(language);
        var starters = new List<string>();
        foreach (var agent in RoutableTargets()) {
            if (agent.Starters is not { Count: > 0 } || string.Equals(agent.Name, exceptAgent, StringComparison.OrdinalIgnoreCase)) {
                continue;
            }
            var candidates = agent.Starters.Where(starter => !string.IsNullOrWhiteSpace(starter.Text)).ToList();
            var starter = candidates.FirstOrDefault(starter => primary is not null && string.Equals(LanguageCode.GetPrimary(starter.Language), primary, StringComparison.OrdinalIgnoreCase))
                ?? candidates.FirstOrDefault(starter => string.IsNullOrWhiteSpace(starter.Language))
                ?? candidates.FirstOrDefault();
            if (starter is not null) {
                starters.Add(starter.Text.Trim());
            }
        }
        return starters;
    }

    /// <summary>The tools given to an agent (case-insensitive), as name and description; empty when it has none.</summary>
    /// <param name="name">The agent name to look up.</param>
    public IReadOnlyList<AgentCapability> ToolsOf(string name) =>
        _tools.TryGetValue(name, out var tools) ? tools : [];
}
