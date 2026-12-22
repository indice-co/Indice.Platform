using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Indice.Features.Agents.Server.Tests;

public class TranslationEndpointsTests : IAsyncLifetime
{
    private IHost _host = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync() {
        _host = new HostBuilder().ConfigureWebHost(builder => {
            builder.UseTestServer();
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?> {
                ["Dex:AzureOpenAI:Endpoint"] = "https://dex.openai.azure.com",
                ["Dex:AzureOpenAI:ApiKey"] = "not-a-key",
                ["Dex:AzureOpenAI:Deployments:Reasoning"] = "reasoning",
                ["Dex:AzureOpenAI:Deployments:Fast"] = "fast",
                ["Dex:AzureOpenAI:Deployments:Embedding"] = "embedding",
                ["Dex:Taxonomy:Languages:0"] = "en",
                ["Dex:Routing:DefaultAgent"] = "auto",
            }));
            builder.ConfigureServices((context, services) => {
                services.AddRouting();
                // As AddMinimalApiDefaults does: the resx files are resolved under the Resources folder.
                services.AddLocalization(options => options.ResourcesPath = "Resources");
                services.AddAgents(context.Configuration, options => options.PathPrefix = "/api");
                services.Configure<RequestLocalizationOptions>(options => {
                    CultureInfo[] cultures = [new("en"), new("el")];
                    options.SupportedCultures = cultures;
                    options.SupportedUICultures = cultures;
                });
            });
            builder.Configure(app => {
                app.UseRouting();
                app.UseEndpoints(endpoints => endpoints.MapAgents());
            });
        }).Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);
        _client = _host.GetTestClient();
    }

    public async ValueTask DisposeAsync() {
        _client.Dispose();
        await _host.StopAsync(TestContext.Current.CancellationToken);
        _host.Dispose();
    }

    [Theory]
    [InlineData("en", "New chat")]
    [InlineData("el", "Νέα συνομιλία")]
    public async Task Translations_Are_Served_As_A_Nested_Graph(string lang, string newChat) {
        var response = await _client.GetAsync($"/api/agents-i18n.{lang}.json", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(newChat, json.RootElement.GetProperty("sidebar").GetProperty("newChat").GetString());
        Assert.Contains("{{name}}", json.RootElement.GetProperty("composer").GetProperty("placeholder").GetString());
    }

    [Fact]
    public async Task Every_Key_Is_Translated_To_Greek() {
        var en = await GetLeavesAsync("en");
        var el = await GetLeavesAsync("el");

        Assert.NotEmpty(en);
        Assert.Equal(en.Keys.Order(), el.Keys.Order());
        // A key missing from the Greek resx falls back to the English value; only these read the same in both:
        // the copyright line has no words to translate, and the token count keeps its "tok" abbreviation.
        string[] sameInBoth = ["chat.copyright", "profile.tokensShort", "sidebar.tagline"];
        Assert.Equal(sameInBoth, en.Keys.Where(key => en[key] == el[key]).Order());
    }

    [Fact]
    public async Task Languages_Lists_The_Host_Supported_Cultures() {
        var response = await _client.GetAsync("/api/languages", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var langs = json.RootElement.EnumerateArray().Select(x => x.GetProperty("lang").GetString()).ToArray();
        Assert.Equal(["en", "el"], langs);
    }

    private async Task<Dictionary<string, string>> GetLeavesAsync(string lang) {
        var body = await _client.GetStringAsync($"/api/agents-i18n.{lang}.json", TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(body);
        var leaves = new Dictionary<string, string>();
        Flatten(json.RootElement, null, leaves);
        return leaves;
    }

    private static void Flatten(JsonElement element, string? prefix, Dictionary<string, string> leaves) {
        if (element.ValueKind == JsonValueKind.Object) {
            foreach (var property in element.EnumerateObject()) {
                Flatten(property.Value, prefix is null ? property.Name : $"{prefix}.{property.Name}", leaves);
            }
            return;
        }
        leaves[prefix!] = element.GetString()!;
    }
}
