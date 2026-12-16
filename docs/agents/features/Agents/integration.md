# Agents integration · v8.64.1 · NuGet: Indice.Features.Agents.Core, Indice.Features.Agents.Server, Indice.Features.Agents.UI
<!-- generated:start -->
Foundation for AI agents/workflows on Microsoft Agent Framework + Azure OpenAI; Dex is the reference RAG agent and chat UI. **Beta: public surface may change.** `net10.0` hosts only; SQL Server 2025 (native `vector`) required.

## Minimal host setup
No host, sample, or test in this repo calls `AddAgents()`/`MapAgents()`/`UseAgentsUI()`. The sketch below is assembled from the extension signatures (`src/Indice.Features.Agents.Server/AgentsServerFeatureExtensions.cs`, `src/Indice.Features.Agents.UI/AgentsUIMiddlewareExtensions.cs`), not copied from a host:
```csharp
builder.Services.AddAgents(builder.Configuration, options => {
    options.PathPrefix = "/api";               // default "/"; the SPA's ApiBase defaults to "/api"
    options.ConfigureAgents = dex => { /* overrides on top of the "Dex" section */ };
});
// optional: builder.Services.AddOperatorWorkflow(builder.Configuration);  // HITL operator agent (Core)
var app = builder.Build();
app.UseAuthentication(); app.UseAuthorization();
app.UseAgentsUI(ui => { ui.Authority = "<idp>"; });  // SPA, client id "dex-ui"
app.MapAgents();
```
- `AddAgents()` calls `AddAgentsCore()` (Core) → also registers the default `knowledge` pipeline. `AddAgentsCore()` alone gives the runner without HTTP (`IDexChatClient`).
- Required: connection string `DexDb` (SQL Server; migrations history table in schema `dex`) or `AgentsOptions.ConfigureDbContext`. No migrations ship in the repo (?): create the schema yourself.
- Startup fails (`ValidateOnStart`, `AgentsOptionsValidator.cs`) unless `Dex:AzureOpenAI:Endpoint`, `ApiKey`, `Deployments:Reasoning|Fast|Embedding`, `Taxonomy:Categories|Languages` are set.

## Options
| Class (file) | Section | Key properties (required **bold**) |
|---|---|---|
| `AgentsOptions` (Core `AgentsOptions.cs`) | `Dex` | `AzureOpenAI` (**Endpoint**, **ApiKey**, **Deployments.Reasoning/Fast/Embedding**, `Deployments.SystemOne`, `SystemOneEndpoint/ApiKey`, `EmbeddingDimensions`=1536), `Retrieval` (`NumberOfCandidates` 10, `NumberOfResults` 5, `QueryExpansion` 2, `MinScore` 0.2, `RerankSnippetLength` 240), `Pipeline` (`EnableRerank`, `EnableQueryRewrite`, `StrictGrounding`), `Session` (`HistoryWindow` 5, `TitleAutoGenerate`, `MaxMessagesPerSession` 10, `MaxSessionsPerUser` 20, `MaxTokensPerSession` 40000, messages), `Ingestion` (`ChunkTargetChars`, `ChunkOverlapChars`, `EmbedBatchSize`, `Enabled`), `Taxonomy` (**Categories**, **Languages**), `Routing.DefaultAgent` (`auto`), `SystemOne` (`Enabled` false, `MinConfidence` 0.85), `DebugMode`, `ConfigureDbContext`, `ConfigureModelOptions` |
| `ModelsOptions` (Core `AgentsOptions.cs`) | `Dex:Models` | `BaseReasoningModelOptions`, `BaseFastModelOptions` (`ChatOptions`; tools via `ConfigureModelOptions`) |
| `AgentsServerOptions` (Server) | none — code only | `PathPrefix` "/", `GroupName` "agents", `ChatRequiredScope` "chat", `IngestRequiredScope` "ingest", `AllowAnonymousChatCreation` false, `GuestToken` (`GuestTokenOptions`: `Authority`, `TokenEndpoint`, `ClientId`, `ClientSecret`, `Scope`, `GrantType` `urn:indice:guest`), `ConfigureAgents` |
| `CustomerWorkflowOptions` (Core) | none — `AddOperatorWorkflow` lambda | `MaxOwnershipValidationAttempts` 3, `MaxOtpValidationAttempts` 3, `PaymentMethods` |
| operator workflow raw keys | `General:*` | **`General:Endpoints:TokenEndpoint`**, **`IdentityMCP`**, **`CasesMCP`**, **`General:Secrets:ClientId/ClientSecret/Scope`** (read with `!` in `AddOperatorWorkflow`) |
| `AgentsUIOptions : SpaUIOptions` (UI) | none — `UseAgentsUI` lambda | `ClientId` "dex-ui", `Scope` "openid profile role email chat", `ApiBase` "/api", `Lang`, `Theme` ("dex"), `AssistantName` ("Dex"), `Widget` |
| `AgentsWidgetOptions` (UI, in progress) | via `AgentsUIOptions.Widget` | `AllowedOrigins` (exact http/https origins, no wildcards) |

## Extension points
- Implement and `TryAdd*` **before** `AddAgents()` (Core uses `TryAdd`): `IDocumentsService` (vector store), `IConversationStore`, `IUsageGuardService`, `IUsersService`, `IChatsService`, `IIngestionPipeline`, `IPromptTemplateRenderer` (prompt source), `ILlmReranker`, `IDexChatClient`, `ICustomerDataCardRenderer`, `IGuestTokenService`, `IMyProfileService`.
- `ISourceLinkGenerator`: `AddAgents()` uses `AddTransient` (not `TryAdd`) — register yours **after** it.
- `ICustomerDataResolver`: keyed by case type code (`CaseDataResolver.ServiceKey` = "ServicePickUp"); `IChallengeValidator`: keyed (`DefaultChallengeValidator.Default`).
- `AgentMessageLocalizer` (virtual step labels/messages): `services.AddIAgentMessageLocalizer<TDescriber>()`.
- Prompts: drop `{ContentRoot}/Prompts/<Name>.txt` (Handlebars; names = `AgentsConstants.PromptDefaults` members) to override the built-in text; cards: `{ContentRoot}/Cards/<DataType>.hbs`.
- Tools shared by steps: `AgentsOptions.ConfigureModelOptions` → `ModelsOptions.*.Tools`. MCP clients: `services.AddMcpClient(name).WithHttpTransport(...)` / `.WithClientCredentialsHttpTransport(...)` (Core `Extensions/McpClientExtensions.cs`, `McpClientOAuthExtensions.cs`).
- **Custom agents/workflows:** `AddRoutableAgent` is `private` in `AgentsFeatureExtensions.cs`. Today a host can only mimic it (keyed scoped `Workflow` by name + singleton `AgentInfo`) — unsupported seam (?).

## Events
Does **not** publish or consume `IPlatformEventService` events. Internally uses MAF workflow events (`AgentResponseUpdateEvent`, `RequestInfoEvent`, `WorkflowErrorEvent`); custom `UsageEvent` (`Core/Workflows/Events/UsageEvent.cs`) is declared but never raised. Client-visible stream: SSE `DexChatResponseUpdate` frames (`DexChatStreamDelta` JSON-Pointer patches, `DexChatStreamError`).

## Authorization
No named policies; checks are inline on each route group (`Server/Endpoints/*Api.cs`):
| Group (prefix = `PathPrefix`) | Requirement |
|---|---|
| `/my/chats` (create, `stream`, `{id}/messages[/stream]`, list, get, delete, `like`) | authenticated + `scope` claim = `ChatRequiredScope` ("chat"); `POST /my/chats` and `/my/chats/stream` `AllowAnonymous` when `AllowAnonymousChatCreation` (guest token minted via `urn:indice:guest`, returned as `GuestSession`) |
| `/agents` (discovery) | same as chats; anonymous when `AllowAnonymousChatCreation` |
| `/my/profile` (GET, PUT) | authenticated only |
| `/sources/{*path}`, `/sources/{sourceId}/favicon`, `/favicons` | anonymous; private documents (`IsPrivate`) need an authenticated user |
| `/documents/ingest`, `/documents/clear` (only if `Dex:Ingestion:Enabled`) | authenticated + (`IngestRequiredScope` "ingest" **or** role `BasicRoleNames.AgentsAdmin` **or** admin) |

## Embedding the UI
- `app.UseAgentsUI(o => ...)` serves the embedded SPA (`Indice.AspNetCore.EmbeddedUI`); `index.html` tokens: `%(Authority)`, `%(ClientId)`, `%(Scopes)`, `%(ApiBase)`, `%(Lang)`, `%(Theme)`, `%(AssistantName)`, `%(DocumentTitle)`, `%(WidgetOrigins)` …
- IdP needs a public SPA client `dex-ui` with scope `chat` (+ `ingest` for ingestion callers); guest chat needs the IdP's guest grant (`AddGuestGrantValidator()` in Indice.Features.Identity.Core) and a backchannel client in `GuestToken`.
- SPA routes: `/` (chat), `/profile` (signed-in), `/auth-callback`, `/auth-renew`, `/logged-out`, `/embed`.
- **Chat widget (in progress, uncommitted):** `<script src="https://<agents host>/widget.js" async>` (`src/Indice.Features.Agents.App/public/widget.js`) draws a launcher that frames `/embed`; attributes `data-theme`, `data-position`, `data-label`, `data-open`, `data-refid`/`data-reftype` (grounds the chat via `ChatTopic`); page API `window.DexWidget` (`open/close/toggle/isOpen/identify`) and `dexwidget:*` events. Allow parent sites in `AgentsUIOptions.Widget.AllowedOrigins` → `Content-Security-Policy: frame-ancestors` on `/embed` and the `postMessage` allow-list (`core/embed/embed-bridge.service.ts`). Visitors chat as guests, so `AllowAnonymousChatCreation` must be on.

## Dependencies on other products
None at compile time. Runtime, string-coupled:
- **Identity**: guest grant `urn:indice:guest` (`CustomGrantTypes.Guest`, Identity.Core) + scopes `chat`/`ingest`, client `dex-ui`, role `AgentsAdmin` (in Indice.Common) — all configured on whatever IdP the host uses.
- **Operator workflow only**: HTTP MCP servers at `General:Endpoints:CasesMCP` and `IdentityMCP` (client-credentials). No MCP server for Cases/Identity exists in this repo; `CaseDataResolver` assumes fields `id`, `data.phoneNumber`, `data.email`, `data.carPlate`.
<!-- generated:end -->
## Breaking-change notes   <!-- review -->
- Beta: expect renames (codename `Dex*` types, `Dex` section) and the custom-agent registration API to change.
