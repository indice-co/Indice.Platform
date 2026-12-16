using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Workflows.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Services;

/// <summary>Generates what a category of the knowledge base covers (a phrase and keywords) from a sample of its documents.</summary>
public interface ICategoryDescriber
{
    /// <summary>Describes the category of <paramref name="profile"/>.</summary>
    /// <param name="profile">The sample of the documents of the category.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<CategoryDescription> DescribeAsync(CategoryProfile profile, CancellationToken cancellationToken = default);
}

/// <summary>
/// The default <see cref="ICategoryDescriber"/>: one call to the Fast model with the <c>CategoryDescriber</c> prompt, in
/// <see cref="AgentsOptions.DiscoveryOptions.DefaultLanguage"/>.
/// </summary>
public sealed class LlmCategoryDescriber : ICategoryDescriber
{
    private readonly AIAgent _agent;

    /// <summary>Creates a new <see cref="LlmCategoryDescriber"/>.</summary>
    public LlmCategoryDescriber(
        [FromKeyedServices(nameof(AgentsOptions.AzureOpenAIDeployments.Fast))] IChatClient chatClient,
        IOptions<AgentsOptions> options,
        IOptions<ModelsOptions> models,
        IPromptTemplateRenderer prompts) {
        var chatOptions = models.Value.BaseFastModelOptions.Clone();
        chatOptions.Instructions = prompts.Render(nameof(AgentsConstants.PromptDefaults.CategoryDescriber), new {
            language = LanguageCode.GetPrimary(options.Value.Discovery.DefaultLanguage) ?? "en",
            maxKeywords = KnowledgeCategory.MaxKeywords,
            keywordMaxLength = KnowledgeCategory.KeywordMaxLength,
        });
        _agent = chatClient.AsAIAgent(options: new ChatClientAgentOptions {
            ChatOptions = chatOptions,
            Name = "DexCategoryDescriber",
        });
    }

    /// <inheritdoc/>
    public async Task<CategoryDescription> DescribeAsync(CategoryProfile profile, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(profile);
        var response = await _agent.RunAsync<DescriptionResult>(profile.FormatPrompt(), cancellationToken: cancellationToken);
        var description = response.Result.Description?.Trim();
        if (description?.Length > KnowledgeCategory.DescriptionMaxLength) {
            description = description[..KnowledgeCategory.DescriptionMaxLength].TrimEnd();
        }
        return new CategoryDescription(string.IsNullOrEmpty(description) ? null : description, KnowledgeCategory.NormalizeKeywords(response.Result.Keywords));
    }

    private sealed class DescriptionResult
    {
        public string? Description { get; set; }
        public List<string>? Keywords { get; set; }
    }
}
