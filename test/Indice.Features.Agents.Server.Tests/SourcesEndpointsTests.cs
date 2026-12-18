using System.Net;
using System.Text;
using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Services;
using Indice.Features.Agents.Core.Workflows.Ingestion;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Indice.Features.Agents.Server.Tests;

public class SourcesEndpointsTests : IAsyncLifetime
{
    private const string Markdown = """
        ---
        title: Front matter
        ---
        # Payments FAQ

        | Fee | Amount |
        |-----|--------|
        | IRIS | 0 € |

        <script>alert('raw')</script>

        [inline](https://example.com){onclick="alert('attr')"}
        """;

    private IHost _host = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync() {
        var documents = new FakeDocumentsService(
            new SourceDocument { Source = "local://help/faq.md", FileName = "faq.md", ContentType = "text/markdown", Data = Encoding.UTF8.GetBytes(Markdown), LastModified = DateTimeOffset.UtcNow },
            new SourceDocument { Source = "local://help/octet.md", FileName = "octet.md", ContentType = "application/octet-stream", Data = Encoding.UTF8.GetBytes("# Octet"), LastModified = DateTimeOffset.UtcNow },
            new SourceDocument { Source = "local://help/guide.pdf", FileName = "guide.pdf", ContentType = "application/pdf", Data = [0x25, 0x50, 0x44, 0x46], LastModified = DateTimeOffset.UtcNow });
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
                services.AddAuthorization();
                services.AddAgents(context.Configuration, options => {
                    options.PathPrefix = "/api";
                    options.MapTranslations = false;
                });
                services.Replace(ServiceDescriptor.Singleton<IDocumentsService>(documents));
            });
            builder.Configure(app => {
                app.UseRouting();
                app.UseAuthorization();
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
    [InlineData("/api/sources/help/faq.md")]
    [InlineData("/api/sources/help/faq.md?download=false")]
    public async Task Markdown_Source_Is_Rendered_As_A_Sandboxed_Html_Page(string url) {
        var response = await _client.GetAsync(url, TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(response.Content.Headers.ContentDisposition);
        Assert.Contains("sandbox", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("<h1 id=\"payments-faq\">Payments FAQ</h1>", html);
        Assert.Contains("<table>", html);
        Assert.Contains("href=\"?download=true\"", html);
        Assert.DoesNotContain("Front matter", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain(" onclick=", html);
        Assert.Contains("<a href=\"https://example.com\">inline</a>", html);
    }

    [Fact]
    public async Task Markdown_Source_Is_Detected_By_Extension_When_The_Content_Type_Is_Generic() {
        var response = await _client.GetAsync("/api/sources/help/octet.md", TestContext.Current.CancellationToken);

        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<h1 id=\"octet\">Octet</h1>", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Markdown_Source_Is_Served_Raw_When_Download_Is_Requested() {
        var response = await _client.GetAsync("/api/sources/help/faq.md?download=true", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/markdown", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("faq.md", response.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal(Markdown, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Non_Markdown_Source_Is_Served_As_Is() {
        var response = await _client.GetAsync("/api/sources/help/guide.pdf", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    private sealed class FakeDocumentsService(params SourceDocument[] documents) : IDocumentsService
    {
        public Task<SourceDocument?> FindBySourceAsync(string source, bool includeData, CancellationToken cancellationToken) =>
            Task.FromResult(documents.FirstOrDefault(document => document.Source == source));

        public Task<Guid> ReplaceAsync(Guid? existingDocumentId, IngestedDocument document, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<RetrievedChunk>> SearchAsync(ReadOnlyMemory<float> queryVector, RetrievalFilters filters, int topK, double minScore, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task ClearAsync() => throw new NotSupportedException();
    }
}
