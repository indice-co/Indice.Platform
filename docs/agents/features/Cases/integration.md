# Cases integration · v8.64.1 · NuGet: Indice.Features.Cases.Core, Indice.Features.Cases.Server, Indice.Features.Cases.Workflows, Indice.Features.Cases.UI
<!-- generated:start -->
## Minimal host setup
No host exists in this repo; the reference composition is in docs/Cases-Product.md §4.3 (template `Indice.Cases/Program.cs`):
```csharp
builder.AddCaseServer(options => { options.PathPrefix = "/api"; });   // Server: Core + management services + endpoints deps
builder.AddCasesWorkflow(options => { options.GetWorkflowAssembly = () => typeof(Program).Assembly; });
var app = builder.Build();
app.UseCasesWorkflow();   // Elsa HTTP activities, designer (/workflow), api/workflow-actions
app.UseCasesUI();         // embedded back-office SPA
app.MapCases();           // {prefix}/my/*, {prefix}/manage/*, workflow-integration, translations
```
- `AddCaseServer` (src/Indice.Features.Cases.Server/CaseServerFeatureExtensions.cs) calls `AddCasesCore()` + `AddCasesManagement()` (src/Indice.Features.Cases.Core/CasesFeatureExtensions.cs); call those directly only for a Core-only host.
- Required config: `ConnectionStrings:CasesDb`, `ConnectionStrings:WorkflowDb`, authority + API secrets `ClientId`/`ClientSecret` (read via `GetAuthority`/`GetApiSecret`, used for the loopback client-credentials clients `cases` and `workflow`), optional `Endpoints:ServerLoopbackUri`.
- **Keep `PathPrefix = "/api"`**: the Workflows client hard-codes `api/manage/workflow-integration/...` (src/Indice.Features.Cases.Workflows/Integrations/CasesManagerHttpClient.cs) while the Server maps it under `{PathPrefix}/manage/workflow-integration`.

## Options
| Class | Bound via | Key properties (default) |
|---|---|---|
| `CasesOptions` (Core) | `AddCasesCore(o => …)`, no config section | `RequiredScope` ("cases"), `UserClaimType` ("sub"), `GroupIdClaimType` ("group_id"), `ReferenceIdClaimType` ("customer_code"), `TinClaimType`, `ReferenceNumberEnabled` (true), `ByPassAccessRulesForElevatedUsers` (true), `DatabaseSchema` ("case", see Gotcha), `ConfigureDbContext` (SQL Server `CasesDb`), `ConfigureDbSeed` |
| `CaseServerOptions : CasesOptions` | `AddCaseServer(o => …)` | `PathPrefix` ("/"), `GroupName` ("manager"), `ConfigureLimitUpload`, `MapTranslations` (true) |
| `CasesWorkflowOptions` | `AddCasesWorkflow(o => …)` | `ConfigureDbContext` (SQL Server `WorkflowDb`), `ConfigureSmtp`, `RetentionServicesEnabled` (true) + `ConfigureRetentionServices` + `RetentionSpecificationFilter`, `GetWorkflowAssembly`, `ServerBaseUrl`, `ServerHttpActivitiesBasePath` ("/http-activities"), `RegisterStaticFiles`/`RegisterControllers`/`RegisterAuthentication` (true), `WorkflowUIClientId` ("cases-ui") |
| `CasesUIOptions : SpaUIOptions` | `UseCasesUI(o => …)` | `ClientId` ("cases-ui"), `Scope` ("openid profile role email cases"), `ApiBase` ("/api"), `PathPrefix` ("/"), `Lang`, `I18nAssets`, `DashboardTags`, `DashboardChannels` (Managed, External), `CaseListColumns`, `CaseListFilters` |
| `ContactProviderIdentityOptions` | `options.UseContactProviderIdentity(o => …)` | `BaseAddress`, `ClientId`, `ClientSecret`, `UserClaimType` |
Attachment storage: `options.UseFileServiceAzure(...)` / `options.UseFileServiceLocal(...)` (keyed `IFileService`, else bytes in `Attachment.Data`).

## Extension points
| Seam | Purpose | Register |
|---|---|---|
| `IContactProvider` | customer search for staff-created cases | `TryAddTransient` before `AddCaseServer`, or `UseContactProviderIdentity` |
| `ICaseDataInitializer` | prefill new case data | DI (default `NoOpCaseDataInitializer`) |
| `ILookupService` | named dropdown sources | `services.AddLookupService<T>("name")` |
| `ICaseAuthorizationService` | extra list filtering / membership | `services.AddCaseAuthorizationService<T>()` |
| `ICasePdfService` / `ICaseTemplateService` | HTML→PDF engine / template rendering | DI (no-op defaults) |
| `IPlatformEventHandler<TEvent>` | react to case events | `services.AddCaseEventHandler<TEvent, THandler>()` |
| `CasesMessageDescriber` | override product messages | `services.AddCasesMessageDescriber<T>()` |
| `ICasesWorkflowManager` | the workflow subsystem behind the case engine | `AddCaseServer` registers `WorkflowHttpServiceClient` (scoped); Core alone registers a "Not implemented" default |
| Elsa activities + bookmarks | custom workflow steps | put them in the assembly returned by `GetWorkflowAssembly`; derive from `BaseCaseActivity` and use `ICasesManager` |
| `ICasesManager` (Workflows) | typed client of the workflow-integration API for your activities | injected; registered by `AddCasesWorkflow` |
Defaults come from `TryAdd*`, so register overrides **before** `AddCaseServer`.

## Events
Published in-process via `IPlatformEventService` (all implement `ICaseEvent`, src/Indice.Features.Cases.Core/Events):
- `CaseSubmittedEvent` (`Case`, `CaseTypeCode`, `WorkflowActor`): on submit (MyCaseService / AdminCaseService). Consumed internally by `StartWorkflowHandler`.
- `CaseMessageCreatedEvent` / `CaseMessageSentEvent` (`CaseId`, `Message`): before / after every comment, attachment, data or checkpoint change (BaseCaseMessageService).
- `CaseDownloadedEvent` (`Case`, `Channel`): PDF download (AdminCasesHandlers / MyCasesHandlers).
Consumes no events from other products.

## Authorization
- Roles (`BasicRoleNames` in Indice.Common): `CasesUser` (Read), `CasesManager` (Manage), `CasesAdministrator` (Administer); `Admin` passes all (`CasesAccessRoleBasedHandler`).
- `manage` groups: Bearer + scope claim `RequiredScope` + `RequireCasesAccess(CasesAccessLevel.Manage)`; writes to case types, checkpoint types, categories, access rules, relations need `Administer`; per-record checks via `RequireCasesRecordAccess(level)` (access rules, `CasesAccessMemberHandler`).
- `my` groups: Bearer + `sub` claim (no scope check); per-case `RequireCasesOwnershipAccess()`.
- Workflow actions additionally require the bookmark's role (`CasesRolesRequirement`, AdminWorkflowInvokerHandlers.cs).
- `manage/workflow-integration`: system client or admin only (IntegrationApi.cs). `api/workflow-actions`, Elsa API and designer: `WorkflowPolicy` = admin, system client or `CasesAdministrator` (override with `AddCasesWorkflowAuthoriationPolicy(configurePolicy)`).
- Helper for hosts: `AuthorizationOptions.AddCasesAccessPolicy(name, level, scope)`.

## Embedding the UI
`app.UseCasesUI(o => …)` serves the embedded `browser/` bundle (src/Indice.Features.Cases.UI/CasesUIMiddlewareExtensions.cs) and fills `index.html` tokens (`%(ApiBase)`, `%(ClientId)`, `%(DashboardTags)`, `%(DashboardChannels)`, `%(CaseListColumns)`, `%(CaseListFilters)`, `%(Lang)`, `%(I18nAssets)`, …). The SPA loads strings from `{ApiBase}/cases-i18n.{lang}.json` (needs `MapTranslations`). Workflow designer: `/workflow` (OIDC client `WorkflowUIClientId`).

## Dependencies on other products
- **Identity** (optional): `ContactProviderIdentityServer` calls Identity's public HTTP API `api/users` and `api/users/{id}` with a client-credentials token for scopes `identity identity:users` (src/Indice.Features.Cases.Core/Services/ContactProviderIdentityServer.cs). HTTP contract only; no code reference. Also relies on an OIDC authority for tokens (any provider).
- No ProjectReference to another product.
<!-- generated:end -->
## Breaking-change notes   <!-- review -->
- 8.64.0: attachments may live in a file service; make `[case].[Attachment].[Data]` nullable before deploying (Core CHANGELOG).
- 8.62.0: `RelationKey` column added; default channels renamed `Agent`→`Managed`, `Customer`→`External` (old values still stored and normalised).
- Workflow instance data/bookmark migrations: src/Indice.Features.Cases.Workflows/UPGRADING.md.
