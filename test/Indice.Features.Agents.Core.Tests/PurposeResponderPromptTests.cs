using System.Text.RegularExpressions;
using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Services;
using Indice.Features.Agents.Core.Workflows.Prompts;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Indice.Features.Agents.Core.Tests;

public class PurposeResponderPromptTests
{
    // Content root without a Prompts folder, so the renderer uses the library defaults.
    private static readonly FileSystemPromptTemplateRenderer Renderer = new(new TestHostEnvironment(Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));

    [Fact]
    public void DefaultPrompt_ListsTheOtherAgentsAndTheTools() {
        var prompt = Renderer.Render(nameof(AgentsConstants.PromptDefaults.PurposeResponder), new {
            strictGrounding = true,
            agents = new[] {
                new {
                    name = "booking",
                    description = "Books a product demo or a meeting with the Indice team.",
                    capabilities = new[] { new { name = "Demo booking", description = "Schedules a demo about an Indice product" } },
                },
            },
            tools = new[] { new { name = "get_weather", description = "Current weather of a city" } },
        }).ReplaceLineEndings("\n");

        Assert.Contains("- booking: Books a product demo or a meeting with the Indice team. Capabilities: Demo booking (Schedules a demo about an Indice product).\n", prompt);
        Assert.Contains("used only when asked explicitly", prompt);
        Assert.Contains("- get_weather: Current weather of a city\n", prompt);
        Assert.Contains("that the AGENT IDENTITY, the outline, the agents, the tools do not state.", prompt);
    }

    [Fact]
    public void DefaultPrompt_WithoutOtherAgentsOrTools_KeepsToTheOutline() {
        var prompt = Renderer.Render(nameof(AgentsConstants.PromptDefaults.PurposeResponder), new {
            strictGrounding = true,
            agents = Array.Empty<object>(),
            tools = Array.Empty<object>(),
        });

        Assert.DoesNotContain("Besides answering", prompt);
        Assert.DoesNotContain("You also have tools", prompt);
        Assert.Contains("that the AGENT IDENTITY, the outline do not state.", prompt);
    }

    [Fact]
    public void DefaultAnswerComposerPrompt_AsksForTheFootnotesTheComposerReads() {
        var prompt = Renderer.Render(nameof(AgentsConstants.PromptDefaults.AnswerComposer), new { strictGrounding = true, tools = Array.Empty<object>() });

        Assert.Contains("<sup>[1]</sup>", prompt);
        Assert.DoesNotContain("[#", prompt);
        // The markers the prompt shows are the ones AnswerComposer turns into citations.
        Assert.Matches(new Regex(@"<sup>\[(\d+)\]</sup>"), prompt);
    }

    [Fact]
    public void DefaultRerankerPrompt_AsksForTheScoresTheRerankerReads() {
        var prompt = Renderer.Render(nameof(AgentsConstants.PromptDefaults.Reranker));

        Assert.Contains("\"scores\"", prompt);
        Assert.Contains("\"index\"", prompt);
        Assert.DoesNotContain("rankedCandidates", prompt);
    }

    [Fact]
    public void GetStarters_OffersOneStarterPerOtherAgent_InTheLanguageAsked() {
        var registry = new AgentInfoRegistry([
            Agent(AgentsConstants.AgentNames.Auto, new AgentStarter("Route me")),
            Agent(AgentsConstants.AgentNames.Knowledge, new AgentStarter("Ask the docs")),
            Agent("booking", new AgentStarter("Book a demo", "en"), new AgentStarter("Κλείσε ένα demo", "el"), new AgentStarter("Another demo", "en")),
            Agent("operator", new AgentStarter("Find a case")),
            Agent("demo"),
            Agent("survey", new AgentStarter("Take the survey", "en")),
        ]);

        Assert.Equal(["Κλείσε ένα demo", "Find a case", "Take the survey"], registry.GetStarters("el-GR", exceptAgent: AgentsConstants.AgentNames.Knowledge));
        Assert.Equal(["Book a demo", "Find a case", "Take the survey"], registry.GetStarters("en", exceptAgent: AgentsConstants.AgentNames.Knowledge));
        Assert.Equal(["Book a demo", "Find a case", "Take the survey"], registry.GetStarters(null, exceptAgent: AgentsConstants.AgentNames.Knowledge));
        Assert.Equal(["Ask the docs", "Book a demo", "Find a case", "Take the survey"], registry.GetStarters("en"));
    }

    private static AgentInfo Agent(string name, params AgentStarter[] starters) =>
        new(name, $"The {name} agent.", ["text/plain"], ["text/markdown"], Starters: starters.Length > 0 ? [.. starters] : null);

    private sealed class TestHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
