namespace Indice.Features.Agents.Core.Models;

// Rich agent metadata
/// <summary>
/// This metadata is used to describe the capabilities of an agent, its input and output content types, and other relevant information.
/// </summary>
public record AgentCapability(string Name, string Description);
/// <summary>
/// This record represents a link related to an agent, such as documentation or a website.
/// </summary>
public record AgentLink(string Type, string Url);
/// <summary>
/// This record represents the author of an agent, including their name, email, and URL.
/// </summary>
public record AgentAuthor(string Name, string? Email = null, string? Url = null);
/// <summary>
/// A conversation starter of an agent: a message a user can send to start using it, offered when the assistant tells what it can do.
/// </summary>
/// <param name="Text">The message, as the user would write it (e.g. "Book a demo").</param>
/// <param name="Language">The language of <paramref name="Text"/> (e.g. <c>en</c>, <c>el</c>), or <c>null</c> for any language.</param>
public record AgentStarter(string Text, string? Language = null);

/// <summary>
/// This record represents the information about an agent, including its name, description, input and output content types, capabilities, domains, tags, links, author, metadata and icon.
/// </summary>
/// <param name="Name">The unique name of the agent.</param>
/// <param name="Description">A description of the agent.</param>
/// <param name="InputContentTypes">The list of input content types that the agent can handle.</param>
/// <param name="OutputContentTypes">The list of output content types that the agent can produce.</param>
/// <param name="Capabilities">The list of capabilities that the agent has.</param>
/// <param name="Domains">The list of domains that the agent is associated with.</param>
/// <param name="Tags">The list of tags that are associated with the agent.</param>
/// <param name="Links">The list of links that are related to the agent.</param>
/// <param name="Author">The author of the agent.</param>
/// <param name="Metadata">Additional metadata about the agent.</param>
/// <param name="Icon">A semantic icon token from <see cref="AgentsConstants.AgentIcons"/> — names what the flow is, leaving the glyph itself to the client.</param>
/// <param name="Starters">Conversation starters of the agent, one or more per language; the assistant offers one of them when asked what it can do.</param>
public record AgentInfo(
    string Name,
    string Description,
    List<string> InputContentTypes,
    List<string> OutputContentTypes,
    List<AgentCapability>? Capabilities = null,
    List<string>? Domains = null,
    List<string>? Tags = null,
    List<AgentLink>? Links = null,
    AgentAuthor? Author = null,
    object? Metadata = null,
    string? Icon = null,
    List<AgentStarter>? Starters = null);
