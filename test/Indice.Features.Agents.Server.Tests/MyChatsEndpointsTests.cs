using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Services;
using Indice.Security;
using Indice.Types;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Server.Tests;

/// <summary>The chat endpoints serve users only: tokens without a subject (e.g. client credentials) are rejected, even when anonymous creation is enabled.</summary>
public class MyChatsEndpointsTests
{
    private const string Scheme = "Test";
    private const string SubjectHeader = "X-Test-Subject";
    private const string ClientHeader = "X-Test-Client";
    private static readonly ChatRequest Question = new() { Text = "Hello" };

    [Theory]
    [InlineData(true, "/api/my/chats")]
    [InlineData(true, "/api/my/chats/stream")]
    [InlineData(false, "/api/my/chats")]
    [InlineData(false, "/api/my/chats/stream")]
    public async Task Creating_a_chat_without_a_subject_is_forbidden(bool allowAnonymousChatCreation, string url) {
        var chats = new RecordingChatsService();
        using var host = await StartAsync(allowAnonymousChatCreation, chats);
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(Question) };
        request.Headers.Add(ClientHeader, "mobile");

        var response = await host.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(chats.UserIds);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Creating_a_chat_with_a_subject_reaches_the_chats_service(bool allowAnonymousChatCreation) {
        var chats = new RecordingChatsService();
        using var host = await StartAsync(allowAnonymousChatCreation, chats);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/my/chats") { Content = JsonContent.Create(Question) };
        request.Headers.Add(SubjectHeader, "alice");

        var response = await host.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(["alice"], chats.UserIds);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<IHost> StartAsync(bool allowAnonymousChatCreation, IChatsService chats) {
        var host = new HostBuilder().ConfigureWebHost(builder => {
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
                services.AddAuthentication(Scheme).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(Scheme, _ => { });
                services.AddAuthorization();
                services.AddAgents(context.Configuration, options => {
                    options.PathPrefix = "/api";
                    options.MapTranslations = false;
                    options.AllowAnonymousChatCreation = allowAnonymousChatCreation;
                });
                services.Replace(ServiceDescriptor.Singleton(chats));
            });
            builder.Configure(app => {
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapAgents());
            });
        }).Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }

    /// <summary>Authenticates a user carrying the subject header, or a client credentials token (no subject) carrying the client header.</summary>
    private sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() {
            var subject = Request.Headers[SubjectHeader].ToString();
            var client = Request.Headers[ClientHeader].ToString();
            if (string.IsNullOrEmpty(subject) && string.IsNullOrEmpty(client)) {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            var claims = new List<Claim> {
                new(BasicClaimTypes.ClientId, string.IsNullOrEmpty(client) ? "web" : client),
                new(BasicClaimTypes.Scope, "chat")
            };
            if (!string.IsNullOrEmpty(subject)) {
                claims.Add(new(BasicClaimTypes.Subject, subject));
            }
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    private sealed class RecordingChatsService : IChatsService
    {
        public List<string?> UserIds { get; } = [];

        public Task<DexChatResponse?> SendAsync(string userId, Guid? conversationId, ChatRequest chatRequest, CancellationToken cancellationToken) {
            UserIds.Add(userId);
            return Task.FromResult<DexChatResponse?>(new DexChatResponse { ConversationId = Guid.NewGuid() });
        }

        public Task<IAsyncEnumerable<SseItem<DexChatResponseUpdate>>?> SendStreamAsync(string userId, Guid? conversationId, ChatRequest chatRequest, CancellationToken cancellationToken) {
            UserIds.Add(userId);
            return Task.FromResult<IAsyncEnumerable<SseItem<DexChatResponseUpdate>>?>(AsyncEnumerable.Empty<SseItem<DexChatResponseUpdate>>());
        }

        public Task<DexConversation?> GetAsync(string userId, Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ResultSet<ConversationListItem>> ListAsync(string userId, ListOptions options, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> DeleteAsync(string userId, Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> SetLikeAsync(string userId, Guid conversationId, Guid messageId, bool? liked, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
