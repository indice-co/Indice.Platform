using System.Net.Mime;
using System.Text.Json.Nodes;
using Indice.Features.Agents.Server;
using Indice.Features.Agents.Server.Endpoints;
using Indice.Security;
using Indice.Types;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Microsoft.AspNetCore.Builder;

/// <summary>HTTP surface for ingestion: single-file Markdown upload.</summary>
internal static class IngestionApi
{
    /// <summary>Maps the <c>/api/ingest</c> endpoint group.</summary>
    public static RouteGroupBuilder MapIngestion(this IEndpointRouteBuilder routes) {
        var options = routes.ServiceProvider.GetRequiredService<IOptions<AgentsServerOptions>>().Value;
        var allowedScopes = new[] { options.IngestRequiredScope }.FilterOutNulls().ToArray();

        var group = routes.MapGroup($"{options.PathPrefix.Value?.TrimEnd('/')}/documents")
                          .WithGroupName(options.ManageGroupName)
                          .WithTags("Documents");
        group.RequireAuthorization(pb => pb.RequireAuthenticatedUser()
                                           .RequireAssertion(context =>  (!string.IsNullOrEmpty(options.IngestRequiredScope) && context.User.HasScope(options.IngestRequiredScope)) || context.User.IsInRole(BasicRoleNames.AgentsAdmin) || context.User.IsAdmin()));
        
        group.WithOpenApiSecurityRequirement("oauth2", allowedScopes);
        group.WithHandledException<BusinessException>()
             .ProducesProblem(StatusCodes.Status401Unauthorized)
             .ProducesProblem(StatusCodes.Status403Forbidden)
             .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("ingest", IngestionHandlers.DocumentIngest).DisableAntiforgery()
             .WithName(nameof(IngestionHandlers.DocumentIngest))
             .Accepts<DocumentIngestRequest>(MediaTypeNames.Multipart.FormData)
             .WithSummary("Ingests a document into the knowledge base.")
             .WithDescription("Uploads a single Markdown file and processes it into the knowledge base.")
             .WithExampleRequestBody(JsonNode.Parse("""
                 {
                   "language": "el",
                   "isPrivate": false,
                   "category": "FAQ",
                   "actualSourceUrl": "",
                   "documentType": "MarkdownFaq"
                 }
                 """)!, contentType: MediaTypeNames.Multipart.FormData);

        group.MapPost("clear",IngestionHandlers.Clear)
            .WithName(nameof(IngestionHandlers.Clear))
            .WithSummary("Clears the knowledge base.")
            .WithDescription("Clears all documents and their chunks from the knowledge base.");

        group.MapGet("suggestions", IngestionHandlers.ListSuggestions)
             .WithName(nameof(IngestionHandlers.ListSuggestions))
             .WithSummary("Lists the curated conversation starters.")
             .WithDescription("Lists the curated conversation starters, ordered by category (general ones first), order and creation. " +
                              "`category` keeps the ones of that category path or nested under it, `language` the ones in that language.");

        group.MapPost("suggestions", IngestionHandlers.CreateSuggestion)
             .WithName(nameof(IngestionHandlers.CreateSuggestion))
             .WithSummary("Adds a curated conversation starter.")
             .WithDescription("Adds a conversation starter offered before the questions of the knowledge base: in the conversations grounded " +
                              "on its category or an ancestor of it, or in every conversation (after the scoped ones) when it has no category; " +
                              "in its language when the user's matches, or in every language when it has none.")
             .WithExampleRequestBody(JsonNode.Parse("""
                 {
                   "text": "How do I reset my password?",
                   "category": "Acme/Faq",
                   "language": "en",
                   "order": 0
                 }
                 """)!);

        group.MapDelete("suggestions/{suggestionId:guid}", IngestionHandlers.DeleteSuggestion)
             .WithName(nameof(IngestionHandlers.DeleteSuggestion))
             .WithSummary("Removes a curated conversation starter.");

        group.MapGet("categories", IngestionHandlers.ListCategories)
             .WithName(nameof(IngestionHandlers.ListCategories))
             .WithSummary("Lists the categories of the knowledge base.")
             .WithDescription("Lists the category paths of the knowledge base, with what their documents cover (a description and keywords, " +
                              "generated from the documents unless curated), ordered by path. `category` keeps the ones of that path or nested " +
                              "under it; `search` matches the path, the description and the keywords.");

        group.MapPut("categories/{categoryId:guid}", IngestionHandlers.UpdateCategory)
             .WithName(nameof(IngestionHandlers.UpdateCategory))
             .WithSummary("Curates a category of the knowledge base.")
             .WithDescription("Sets what the documents of a category cover and embeds it again. A locked category keeps its description and " +
                              "keywords whatever its documents; an unlocked one has them regenerated once its documents change.")
             .WithExampleRequestBody(JsonNode.Parse("""
                 {
                   "description": "Debit and credit cards: issuing, activation, limits, fees and lost or stolen cards.",
                   "keywords": [ "cards", "debit card", "credit card", "κάρτες" ],
                   "isLocked": true
                 }
                 """)!);

        group.MapPost("categories/refresh", IngestionHandlers.RefreshCategories)
             .WithName(nameof(IngestionHandlers.RefreshCategories))
             .WithSummary("Regenerates the categories of the knowledge base.")
             .WithDescription("Synchronizes the categories with the documents, then regenerates the description and keywords (unless curated) " +
                              "and the embedding of the stale ones, or of every one with `force`. Runs in the request; it may take a while.");

        return group;
    }
}
