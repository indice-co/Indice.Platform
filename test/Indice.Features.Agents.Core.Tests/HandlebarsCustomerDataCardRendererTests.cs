using System.Text;
using System.Text.Json;
using Indice.Features.Agents.Core.Workflows.Cards;
using Indice.Features.Agents.Core.Workflows.State;

namespace Indice.Features.Agents.Core.Tests;

public class HandlebarsCustomerDataCardRendererTests
{
    [Fact]
    public void Render_UsesRawJsonAndRendersDefaultFields() {
        var directory = Path.Join(Path.GetTempPath(), $"indice-cards-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var templatePath = Path.Join(directory, "Example.hbs");
        try {
            File.WriteAllText(templatePath, "{{raw.meta.a}}|{{#each raw.items}}{{@index}}:{{title}};{{/each}}|{{raw.items.[1].title}}|{{#if raw.empty}}bad{{else}}empty{{/if}}|[{{raw.missing}}]|{{#each fields}}{{label}}={{value}};{{/each}}");
            var renderer = new HandlebarsCustomerDataCardRenderer(directory);
            var data = JsonSerializer.Deserialize<JsonElement>("""{"meta":{"a":"nested"},"items":[{"title":"first"},{"title":"second"}],"empty":[]} """);

            var result = renderer.Render(new CustomerData { DataType = "Example", ReferenceId = "1", Data = data });

            Assert.Equal("nested|0:first;1:second;|second|empty|[]|Meta › A=nested;Items › 1 › Title=first;Items › 2 › Title=second;", Encoding.UTF8.GetString(result.Data.Span));
        } finally {
            File.Delete(templatePath);
            Directory.Delete(directory);
        }
    }
}
