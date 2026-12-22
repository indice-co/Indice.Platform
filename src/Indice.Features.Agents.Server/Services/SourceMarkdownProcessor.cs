using Indice.Services;
using Markdig;
using Markdig.Extensions.GenericAttributes;

namespace Indice.Features.Agents.Server.Services;

/// <summary>
/// <see cref="IMarkdownProcessor"/> used to render local markdown sources as a browser friendly html page.
/// Source documents are ingested content and therefore untrusted, so raw html and generic attributes (<c>{onclick=...}</c>) are disabled.
/// </summary>
internal sealed class SourceMarkdownProcessor : IMarkdownProcessor
{
    /// <summary>The service key the processor is registered with.</summary>
    public const string ServiceKey = "agents-sources";

    private static readonly MarkdownPipeline Pipeline = CreatePipeline();

    public string Convert(string markdown) => Markdown.ToHtml(markdown, Pipeline);

    public void Convert(string markdown, TextWriter writer) => Markdown.ToHtml(markdown, writer, Pipeline);

    private static MarkdownPipeline CreatePipeline() {
        var builder = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .UseYamlFrontMatter()
            .DisableHtml();
        builder.Extensions.RemoveAll(extension => extension is GenericAttributesExtension);
        return builder.Build();
    }
}
