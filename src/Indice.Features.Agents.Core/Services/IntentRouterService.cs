using Indice.Features.Agents.Core.Extensions;
using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Workflows;
using Indice.Features.Agents.Core.Workflows.Ports;
using Indice.Features.Agents.Core.Workflows.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// Master intent router. Classifies the latest user message against the <see cref="AgentInfoRegistry"/> of
/// available agents and returns the name of the agent that should handle it, or an out-of-scope decision
/// when no registered agent fits. It asks the system-one decision model (<see cref="ISystemOneClient"/>) first when
/// one is configured, and falls back to one Reasoning-model call when that model is off, fails or is unsure. It mirrors
/// <c>IntentClassifier</c>, but routes <em>across</em> agents rather than classifying intent <em>within</em> the knowledge pipeline.
/// </summary>
/// <remarks>
/// What each agent covers comes from its <see cref="AgentInfo.Domains"/> and from the <see cref="IAgentDomainsProvider"/> services keyed by its
/// name, asked on every request within the category scope of the conversation (<see cref="ChatTopic.Category"/>): the knowledge agent lists
/// the categories of its knowledge base, so its domains follow what is ingested.
/// </remarks>
public class IntentRouterService
{
    private readonly IChatClient _chatClient;
    private readonly ModelsOptions _models;
    private readonly IPromptTemplateRenderer _prompts;
    private readonly UserClaimsAIContextProvider _userClaimsProvider;
    private readonly ConversationStoreChatHistoryProvider _historyProvider;
    private readonly IServiceProvider _serviceProvider;
    private readonly AgentInfoRegistry _registry;

    private readonly AgentsOptions.RoutingOptions _routing;
    private readonly ISystemOneClient _systemOne;
    private readonly IConversationStore _store;
    private readonly PersistedCheckpointStore _checkpoints;
    private readonly AgentMessageLocalizer _localizer;
    private readonly ILogger<IntentRouterService> _logger;
    private readonly bool _systemOneEnabled;
    private readonly double _minConfidence;
    private readonly IReadOnlyList<object> _systemOneTools;

    /// <summary>Creates a new <see cref="IntentRouterService"/>.</summary>
    public IntentRouterService([FromKeyedServices(nameof(AgentsOptions.AzureOpenAIDeployments.Reasoning))] IChatClient chatClient, IOptions<AgentsOptions> agentsOptions, IOptions<ModelsOptions> models, IPromptTemplateRenderer prompts,
        AgentInfoRegistry registry, UserClaimsAIContextProvider userClaimsProvider, ConversationStoreChatHistoryProvider historyProvider,
        ISystemOneClient systemOne, IConversationStore store, PersistedCheckpointStore checkpoints, AgentMessageLocalizer localizer, IServiceProvider serviceProvider,
        ILogger<IntentRouterService> logger) {
        _chatClient = chatClient;
        _models = models.Value;
        _prompts = prompts;
        _userClaimsProvider = userClaimsProvider;
        _historyProvider = historyProvider;
        _serviceProvider = serviceProvider;
        _registry = registry;
        _checkpoints = checkpoints;
        _routing = agentsOptions.Value.Routing;
        _systemOne = systemOne;
        _store = store;
        _localizer = localizer;
        _logger = logger;
        _systemOneEnabled = agentsOptions.Value.SystemOne.Enabled && !string.IsNullOrWhiteSpace(agentsOptions.Value.AzureOpenAI.Deployments.SystemOne);
        _minConfidence = agentsOptions.Value.SystemOne.MinConfidence;
        _systemOneTools = registry.RoutableTargets().SelectMany(agent => registry.ToolsOf(agent.Name)).Select(tool => (object)new { name = tool.Name, description = tool.Description.TrimEnd('.') }).ToList();
    }

    /// <summary>The instructions of the Reasoning-model router: the <c>IntentRouter</c> prompt with the agents and their <paramref name="domains"/>.</summary>
    private string RenderInstructions(IReadOnlyDictionary<string, IReadOnlyList<string>> domains) =>
        _prompts.Render(nameof(AgentsConstants.PromptDefaults.IntentRouter), new {
            agents = _registry.RoutableTargets().Select(agent => new {
                name = agent.Name,
                description = agent.Description,
                capabilities = (agent.Capabilities ?? []).Select(capability => new { name = capability.Name, description = capability.Description.TrimEnd('.') }).ToList(),
                domains = domains.TryGetValue(agent.Name, out var agentDomains) ? agentDomains : agent.Domains ?? [],
                tools = _registry.ToolsOf(agent.Name).Select(tool => new { name = tool.Name, description = tool.Description.TrimEnd('.') }).ToList()
            }).ToList(),
        });

    private AIAgent CreateAgent(string instructions) {
        var chatOptions = _models.BaseReasoningModelOptions.Clone();
        chatOptions.Instructions = instructions;
        return _chatClient.AsAIAgent(
            options: new ChatClientAgentOptions() {
                ChatOptions = chatOptions,
                AIContextProviders = [_userClaimsProvider],
                Name = "DexIntentRouter",
                ChatHistoryProvider = _historyProvider,
                // Chat completions is stateless; the M.E.AI OpenAI client echoes the request ConversationId onto
                // the response, which the agent would otherwise misread as server-side history and throw.
                ThrowOnChatHistoryProviderConflict = false
            });
    }

    /// <summary>Routes the latest user message to the agent that should handle it.</summary>
    /// <remarks>
    /// A workflow waiting for user input keeps the turn: a reply to a port request, or a plain-text message while a port
    /// request is still pending (coerced into the port's response), goes to the agent owning the request's checkpoint
    /// without classification. Only an explicit agent selection takes precedence.
    /// </remarks>
    /// <param name="message">The latest user message.</param>
    /// <param name="chatOptions">The chat options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// A <see cref="RouteDecision"/> whose <see cref="RouteDecision.AgentName"/> is the chosen agent, or
    /// <c>null</c> with a populated <see cref="RouteDecision.Reason"/> when the request is out of scope.
    /// </returns>
    public async Task<RouteDecision> RouteAsync(ChatMessage message, ChatOptions chatOptions, CancellationToken cancellationToken = default) {
        if (await TryRouteToActiveWorkflowAsync(message, chatOptions.ConversationId, cancellationToken) is { } pinned) {
            return pinned;
        }
        var suggestedAgent = chatOptions.Instructions;

        suggestedAgent = suggestedAgent?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(suggestedAgent)) {
            suggestedAgent = _routing.DefaultAgent?.Trim().ToLowerInvariant();
        }
        if (!string.Equals(suggestedAgent, AgentsConstants.AgentNames.Auto, StringComparison.OrdinalIgnoreCase)) {
            suggestedAgent = string.IsNullOrWhiteSpace(suggestedAgent) ? AgentsConstants.AgentNames.Knowledge : suggestedAgent;
            var selected = _registry.Find(suggestedAgent);
            if (selected is null) {
                return new RouteDecision {
                    Reason = $"Agent '{suggestedAgent}' is not registered.",
                    HasError = true
                };
            }
            return new RouteDecision {
                AgentName = selected.Name,
                Reason = "User selection",
                IsInScope = true,
            };
        }
        if (_registry.RoutableTargets().Any(x => x.Name == AgentsConstants.AgentNames.Operator) && TryGetChatTopic(message, out var topic)) {
            return new RouteDecision {
                AgentName = AgentsConstants.AgentNames.Operator,
                IsInScope = true
            };
        }
        // System-one first; null means it is off, failed or unsure — the Reasoning-model agent decides instead.
        var domainsContext = new AgentDomainsContext(GetCategoryScope(message), message.Text, _serviceProvider.GetService<AgentsClaimsPrincipalSelector>()?.Invoke());
        var domains = await GetDomainsAsync(domainsContext, cancellationToken);
        return await RouteWithSystemOneAsync(message, chatOptions.ConversationId, domainsContext, domains, cancellationToken)
            ?? await RouteWithLlmAsync(message, chatOptions.ConversationId, domains, cancellationToken);
    }

    /// <summary>The domains of every routable agent: its static <see cref="AgentInfo.Domains"/> and those of its <see cref="IAgentDomainsProvider"/> services.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetDomainsAsync(AgentDomainsContext context, CancellationToken cancellationToken) {
        var result = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var agent in _registry.RoutableTargets()) {
            var domains = new List<string>(agent.Domains ?? []);
            foreach (var provider in _serviceProvider.GetKeyedServices<IAgentDomainsProvider>(agent.Name)) {
                try {
                    domains.AddRange(await provider.GetDomainsAsync(context, cancellationToken));
                } catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested) {
                    _logger.LogWarning(exception, "Failed to get the domains of agent {AgentName}; routing without them.", agent.Name);
                }
            }
            result[agent.Name] = domains.Where(domain => !string.IsNullOrWhiteSpace(domain)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        return result;
    }

    /// <summary>Whether one of the <see cref="IAgentDomainsProvider"/> services of the routable agents covers the message.</summary>
    private async Task<bool> IsCoveredAsync(AgentDomainsContext context, CancellationToken cancellationToken) {
        foreach (var agent in _registry.RoutableTargets()) {
            foreach (var provider in _serviceProvider.GetKeyedServices<IAgentDomainsProvider>(agent.Name)) {
                try {
                    if (await provider.CoversAsync(context, cancellationToken)) {
                        _logger.LogDebug("The domains of agent {AgentName} cover the message.", agent.Name);
                        return true;
                    }
                } catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested) {
                    _logger.LogWarning(exception, "Failed to match the message against the domains of agent {AgentName}.", agent.Name);
                }
            }
        }
        return false;
    }

    private async Task<RouteDecision> RouteWithLlmAsync(ChatMessage message, string? conversationId, IReadOnlyDictionary<string, IReadOnlyList<string>> domains, CancellationToken cancellationToken) {
        try {
            var agent = CreateAgent(RenderInstructions(domains));
            var session = await agent.CreateSessionAsync(cancellationToken);
            if (conversationId is not null) {
                ConversationStoreChatHistoryProvider.SetSessionId(session, Guid.Parse(conversationId));
            }
            var response = await agent.RunAsync<RouteDecision>(message.Text, session, cancellationToken: cancellationToken);
            var result = response.Result;
            var target = result.IsInScope ? _registry.Find(result.AgentName ?? string.Empty) : null;
            return new RouteDecision {
                AgentName = target?.Name,
                Reason = result.Reason,
                IsInScope = target is not null
            };
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            return new RouteDecision {
                Reason = exception.Message,
                IsInScope = false,
                HasError = true
            };
        }
    }

    private async Task<RouteDecision?> RouteWithSystemOneAsync(ChatMessage message, string? conversationId, AgentDomainsContext domainsContext,
        IReadOnlyDictionary<string, IReadOnlyList<string>> domains, CancellationToken cancellationToken) {
        if (!_systemOneEnabled) {
            return null;
        }
        if (string.IsNullOrWhiteSpace(message.Text)) {
            return null;
        }
        SystemOneDecision decision;
        try {
            var history = Guid.TryParse(conversationId, out var id) && id != Guid.Empty
                ? await _store.GetHistoryAsync(id, cancellationToken)
                : [];
            var turns = history.Where(turn => !string.IsNullOrWhiteSpace(turn.Text))
                .Select(turn => new SystemOneTurn { Role = turn.Role.Value, Text = turn.Text })
                .ToList();
            var context = _prompts.Render(nameof(AgentsConstants.PromptDefaults.IntentRouterSystemOne), new {
                tools = _systemOneTools,
                domains = domains.Values.Any(agentDomains => agentDomains.Count > 0),
            });
            decision = await _systemOne.DecideAsync(new SystemOneDecisionRequest {
                State = new SystemOneState {
                    Context = string.IsNullOrWhiteSpace(context) ? null : context.Trim(),
                    History = turns.Count > 0 ? turns : null,
                    Message = message.Text,
                },
                Questions = {
                    [InScopeQuestion] = SystemOneQuestion.Noul("Can one of the assistant's agents handle the latest message?",
                        whenTrue: "One of the agents can handle it, including a follow-up to an earlier turn",
                        whenFalse: "None of the agents can handle the message, including any follow-up to an earlier turn"),
                    [AgentQuestion] = SystemOneQuestion.Choice("Which agent should handle the latest message? A follow-up belongs to the agent that handled the previous turn.",
                        // The option text of an agent: its description and capabilities, as registered in its AgentInfo, and its domains.
                        _registry.RoutableTargets().ToDictionary(agent => agent.Name, agent => string.Concat(
                            agent.Description,
                            agent.Capabilities is { Count: > 0 } capabilities ? $" Capabilities: {string.Join("; ", capabilities.Select(capability => $"{capability.Name} - {capability.Description.TrimEnd('.')}"))}." : null,
                            domains.TryGetValue(agent.Name, out var agentDomains) && agentDomains.Count > 0 ? $" Domains: {string.Join("; ", agentDomains)}." : null))),
                }
            }, cancellationToken);
        } catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested) {
            _logger.LogWarning(exception, "System-one routing failed; falling back to the LLM.");
            return null;
        }
        var inScopeAnswer = decision.Get(InScopeQuestion);
        if (inScopeAnswer is null || inScopeAnswer.Confidence < _minConfidence) {
            _logger.LogDebug("System-one is unsure whether the message is in scope (confidence {Confidence}); falling back to the LLM.", inScopeAnswer?.Confidence);
            return null;
        }
        if (!inScopeAnswer.IsTrue) {
            // A rejection is final only when no agent's domains cover the message; otherwise the LLM, which reads them in full, decides.
            if (await IsCoveredAsync(domainsContext, cancellationToken)) {
                _logger.LogDebug("System-one finds the message out of scope, but the domains of an agent cover it; falling back to the LLM.");
                return null;
            }
            return new RouteDecision {
                Reason = _localizer.OutOfScopeReply,
                IsInScope = false
            };
        }
        // The agent only matters for an in-scope message (no agent fits an out-of-scope one); there an unsure one goes to the LLM.
        var agentAnswer = decision.Get(AgentQuestion);
        if (agentAnswer?.Choice is null || agentAnswer.Confidence < _minConfidence) {
            _logger.LogDebug("System-one is unsure about the agent (choice {Choice}, confidence {Confidence}); falling back to the LLM.", agentAnswer?.Choice, agentAnswer?.Confidence);
            return null;
        }
        var agent = _registry.Find(agentAnswer.Choice);
        return agent is null ? null : new RouteDecision {
            AgentName = agent.Name,
            IsInScope = true
        };
    }

    /// <summary>
    /// Keeps the user inside a workflow that is waiting for input. A reply to a port request (function result) goes to the
    /// agent that owns the request's checkpoint; a plain-text reply while a port request is still pending goes there too,
    /// coerced into the port's response so the run resumes from the checkpoint instead of being re-classified.
    /// </summary>
    private async Task<RouteDecision?> TryRouteToActiveWorkflowAsync(ChatMessage message, string? conversationId, CancellationToken cancellationToken) {
        if (!Guid.TryParse(conversationId, out var id) || id == Guid.Empty) {
            return null;
        }
        if (message.HasFunctionResultContent()) {
            var callId = message.GetFunctionResultContentCallId();
            return await PinAsync(id, callId.CheckpointId, cancellationToken);
        }
        var history = await _store.GetHistoryAsync(id, cancellationToken);
        if (!history.TryGetPendingPortRequest(out var pendingRequest)) {
            return null;
        }
        var decision = await PinAsync(id, AgentFunctionCallId.Parse(pendingRequest.CallId).CheckpointId, cancellationToken);
        if (decision is not null && PortResponseCoercer.TryCoerce(pendingRequest, message.Text, out var result)) {
            message.Contents.Insert(0, result!);
        }
        return decision;
    }

    private async Task<RouteDecision?> PinAsync(Guid conversationId, string? checkpointId, CancellationToken cancellationToken) {
        if (string.IsNullOrWhiteSpace(checkpointId)) {
            return null;
        }
        var session = await _checkpoints.FindSessionByCheckpointIdAsync(conversationId, checkpointId, cancellationToken);
        var agent = session?.AgentName is { } agentName ? _registry.Find(agentName) : null;
        if (agent is null) {
            return null;
        }
        _logger.LogDebug("Workflow of agent {AgentName} is waiting for input (checkpoint {CheckpointId}); pinning the turn to it.", agent.Name, checkpointId);
        return new RouteDecision {
            AgentName = agent.Name,
            Reason = "Workflow in progress",
            IsInScope = true
        };
    }

    private const string InScopeQuestion = "in_scope";
    private const string AgentQuestion = "agent";

    private static bool TryGetChatTopic(ChatMessage message, out ChatTopic? topic) {
        topic = null;
        return message.AdditionalProperties?.TryGetValue("ChatTopic", out topic) == true
            && topic is not null
            && !string.IsNullOrWhiteSpace(topic.ReferenceId);
    }

    /// <summary>The category path the conversation is grounded on, as <c>IntentClassifier</c> reads it.</summary>
    private static string? GetCategoryScope(ChatMessage message) =>
        message.TryGetAdditionalProperty<ChatTopic>(nameof(ChatTopic), out var topic) ? CategoryPath.Normalize(topic.Category) : null;
}
