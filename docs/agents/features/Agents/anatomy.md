# Agents anatomy · v8.64.1
<!-- generated:start -->
**What it is:** a foundation for building and orchestrating AI agents as **Microsoft Agent Framework (MAF) workflows** (`Microsoft.Agents.AI.Workflows` + `Microsoft.Extensions.AI` + Azure OpenAI). Each agent is a keyed `Workflow` plus `AgentInfo` metadata; a master router picks one per turn. **Dex** (config `Dex`, connection string `DexDb`, schema `dex`, client `dex-ui`) is the reference implementation: the `knowledge` RAG agent and its chat UI. **Beta, in flux.** Product doc: [docs/Agents-Product.md](../../../Agents-Product.md) (currently empty).

## Projects
All four are **`net10.0` only** (csproj clears `TargetFrameworks`); version `$(VersionPrefixAgents)`.
- **Core** `src/Indice.Features.Agents.Core`: options, `AgentsDbContext` (schema `dex`), MAF workflows and steps, chat runner (`AgentsChatClient` / `IDexChatClient`), services, ingestion, generic MCP-client DI helpers (`Extensions/McpClient*.cs`). Refs: `Indice.EntityFrameworkCore`.
- **Server** `src/Indice.Features.Agents.Server`: `AddAgents()` / `MapAgents()`, Minimal-API endpoints under `Endpoints/`, FluentValidation validators, guest-token + profile services. Refs: `Indice.AspNetCore`, Agents.Core.
- **UI** `src/Indice.Features.Agents.UI`: `UseAgentsUI()` embeds the SPA (`dist/dex-app`) + `browser/index.html`; widget framing headers (in progress). Refs: `Indice.AspNetCore.EmbeddedUI`, Agents.App (Debug only).
- **App** `src/Indice.Features.Agents.App` (`.esproj`, npm `indice.dex.app`): Angular 20 zoneless, Tailwind v4 + daisyUI, `@indice/ng-auth`. Pages: chat, profile, `/embed`.
- No ProjectReference to any other product vertical.

## Domain model
`src/Indice.Features.Agents.Core/Data/` (+ `Data/Mappings/*Map.cs`):
- `DbDocument`: an ingested knowledge source; unique `Source`, `ContentHash` (idempotency), `Status` (`DocumentStatus`: Pending, Ingested, Failed), `IsPrivate`; 1→N `DbChunk`, optional `DbBlob`.
- `DbChunk`: chunk text + `Embedding` (`SqlVector<float>`, column `vector(1536)`), denormalized `Category`/`Language` filters; unique (`DocumentId`, `ChunkIndex`).
- `DbBlob`: optional binary payload of a document.
- `DbConversation`: a chat session owned by `UserId` (`sub`); token counters, `MessageCount`, `Pin`, `ReadOnly`, `Hidden`, optional `Topic` (`ChatTopic`: external `ReferenceId`/`ReferenceType`); 1→N `DbMessage`.
- `DbMessage`: one persisted turn half (`Role`, `Contents` as `AIContent` list, token cost, `Liked`); N `DbCitation` → `DbChunk`.
- `DbProfile`: per-user claims snapshot + preferences (`PreferredLanguage`, `ResponseStyle`, `PreferredCategories`).
- `DbCheckpoint`: opaque MAF workflow checkpoint per run (= conversation id), via `Workflows/PersistedCheckpointStore.cs`.

## Main flows
1. **Chat turn (streamed)**: `POST {prefix}/my/chats/stream` → `MyChatsHandlers.StreamCreate` → `IChatsService.SendStreamAsync` (`Services/ChatsService.cs`: `IUsageGuardService` limits) → `AgentsChatClient` → `IntentRouterService.RouteAsync` picks the agent (`Routing.DefaultAgent`, normally `auto`) → keyed `Workflow` run by `InProcessExecution.RunStreamingAsync` with `CheckpointManager` → MAF events (`AgentResponseUpdateEvent`, `RequestInfoEvent`, `WorkflowErrorEvent`) → `DexChatStreamProjector` → SSE `DexChatResponseUpdate` frames → `IConversationStore.AppendTurnAsync` persists the turn.
2. **Knowledge (RAG) agent** (`AddAgentsDefaultPipeline` in `AgentsFeatureExtensions.cs`): `IntentClassifier` → switch: purpose → `PurposeResponder`; in scope → `QueryRewriter` → `Retriever` (`IDocumentsService.SearchAsync`, `EF.Functions.VectorDistance("cosine", …)` in `Services/DocumentsService.cs`) → `Reranker` (`ILlmReranker`) → `AnswerComposer` (grounded answer + citations); else `OutOfScopeResponder`.
3. **Human-in-the-loop (operator agent)** (`AddOperatorWorkflow`, opt-in): `OperationSelectionStep` → request ports (`Workflows/Ports/*`) pause the run as `RequestInfoEvent`s; the client answers with a function-result part and `AgentsChatClient` resumes from the checkpoint (`ResumeStreamingAsync`). Steps call external MCP servers (`cases`, `id`) for case data and OTP; payment is a demo (`PaymentCompletedStep`).
4. **Ingestion**: `POST {prefix}/documents/ingest` → `IngestionHandlers.DocumentIngest` → `IIngestionPipeline.IngestAsync` (`Workflows/Ingestion/IngestionPipeline.cs`): chunk (`FaqChunker` / `MarkdownChunker` by `DocumentType`) → taxonomy check → skip if `ContentHash` unchanged → embed in batches → `IDocumentsService.ReplaceAsync` (set-based delete + insert, `Status = Ingested`).
5. **Profile**: `GET/PUT {prefix}/my/profile` → `IMyProfileService` (Server) → `IUsersService.UpsertFromClaimsAsync` / `UpdatePreferencesAsync`.

## Where changes go
| To add… | Put it in | Follow this exemplar |
|---|---|---|
| an API endpoint | `Server/Endpoints/<Area>Api.cs` + `<Area>Handlers.cs`, service in Core or `Server/Services`; map it from `MapAgents()` | `src/Indice.Features.Agents.Server/Endpoints/MyProfileApi.cs` + `MyProfileHandlers.cs` + `Services/MyProfileService.cs` |
| request validation | `Server/Endpoints/<Area>Validators.cs` (auto-wired by `AddEndpointParameterFluentValidation`) | `src/Indice.Features.Agents.Server/Endpoints/MyChatsValidators.cs` (tested) |
| an entity + EF configuration | `Core/Data/Db<X>.cs` + `Core/Data/Mappings/Db<X>Map.cs` + `DbSet` in `AgentsDbContext` | `src/Indice.Features.Agents.Core/Data/DbProfile.cs` + `Data/Mappings/DbProfileMap.cs` |
| a migration | **none in repo?** — no `Migrations/` folder and no `Migrate()`/`EnsureCreated` call; schema lifecycle appears host-owned | — |
| a service / business rule | `Core/Services/I<X>Service.cs` + `<X>Service.cs`, `TryAddTransient` in `AgentsFeatureExtensions.cs` or `AgentsServerFeatureExtensions.cs` | `src/Indice.Features.Agents.Core/Services/UsageGuardService.cs` |
| a workflow step | `Core/Workflows/Steps/<X>.cs` deriving MAF `Executor<TIn,TOut>`; register transient; wire in the workflow factory | `src/Indice.Features.Agents.Core/Workflows/Steps/Retriever.cs` |
| a new agent (workflow) | factory + `AgentInfo` in `AgentsFeatureExtensions.cs` via `AddRoutableAgent` (**private**; no public API yet?) | `AddAgentsDemoPipeline` + `src/Indice.Features.Agents.Core/Workflows/Demo/DemoWorkflow.cs` |
| a human-in-the-loop pause | `Core/Workflows/Ports/<X>RequestPort.cs` | `src/Indice.Features.Agents.Core/Workflows/Ports/OtpRequestPort.cs` |
| a prompt | constant in `AgentsConstants.PromptDefaults` + case in `FileSystemPromptTemplateRenderer` fallback switch | `src/Indice.Features.Agents.Core/Workflows/Prompts/FileSystemPromptTemplateRenderer.cs` |
| an event or event handler | MAF `WorkflowEvent` subclass under `Core/Workflows/Events/` (no `IPlatformEventService`) | `src/Indice.Features.Agents.Core/Workflows/Events/UsageEvent.cs` (declared, never emitted) |
| an Angular page | `src/Indice.Features.Agents.App/src/app/features/<area>/` + route in `app.routes.ts` | `src/Indice.Features.Agents.App/src/app/features/profile/` |
| a chat message part renderer | `src/app/features/chat/parts/chat-<x>.component.ts` | `src/Indice.Features.Agents.App/src/app/features/chat/parts/chat-callout.component.ts` |
| an Angular API call | regenerate `core/services/dex-api.service.ts` (NSwag, `dex-api.nswag` + `dex-openapi.json`); SSE goes through `chat-stream.service.ts` | `src/Indice.Features.Agents.App/src/app/core/services/chat-stream.service.ts` |

## Tests
- `test/Indice.Features.Agents.Core.Tests` (xUnit, `net10.0`, EF InMemory, user secrets). No shared fixture: tests build a `ServiceCollection` inline or hand-roll fakes. Exemplars: `Streaming/ChatsServiceStreamingTests.cs` (fakes `FakeConversationStore`, `FakeDexChatClient`, `FakeUsageGuard` — no Moq), `WorkflowTests.cs` (InMemory `AgentsDbContext` + `PersistedCheckpointStore`), `MarkdownChunkerTests.cs`.
- Real-DB / real-model tests are `Skip`ped: `DocumentsSearchQueryTests.cs` (`UseSqlServer`, vector search), `McpToolsTests.cs` (user secrets).
- `test/Indice.Features.Agents.Server.Tests`: only `ChatRequestValidatorTests.cs`; no endpoint/integration tests.
- SPA: `*.spec.ts` beside components (Jasmine); the `.esproj` disables test runs on build.
<!-- generated:end -->
## Product-specific conventions   <!-- review -->
- `net10.0`-only and SQL Server 2025 native `vector(N)`; no external vector DB. Vector column is hard-coded to `AgentsOptions.EmbeddingDimensionsDefault` (1536) in `DbChunkMap.cs`, independent of `AzureOpenAI.EmbeddingDimensions`.
- Orchestration is MAF workflows + checkpoints, **not** Elsa, Quartz, or `IPlatformEventService`.
- Internal codename "Dex" leaks into public names (`IDexChatClient`, `DexChatResponse`, config section `Dex`, schema `dex`).
- Prompts load from `{ContentRoot}/Prompts/{name}.txt` with built-in fallbacks; operator data cards from `Cards/{DataType}.hbs` (`HandlebarsCustomerDataCardRenderer`).
- Validators live in `Server/Endpoints/*Validators.cs`, not `Services/Validators/` (one exception: `Core/Services/Validators/DocumentIngestRequestValidator.cs`).
- Authorization is inline scope/role checks on route groups, not named policies (see integration.md).
