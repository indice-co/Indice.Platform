# Cases anatomy · v8.64.1
<!-- generated:start -->
Product doc: docs/Cases-Product.md · Workflow upgrade notes: src/Indice.Features.Cases.Workflows/UPGRADING.md · Schema SQL per release: src/Indice.Features.Cases.Core/CHANGELOG.md

## Projects
- **Core** (`src/Indice.Features.Cases.Core`): `CasesDbContext` (schema `case`), entities, per-entity services, events, no-op extension-point defaults. `AddCasesCore()` / `AddCasesManagement()` in `CasesFeatureExtensions.cs`. Refs: Indice.Services, Indice.EntityFrameworkCore.
- **Server** (`src/Indice.Features.Cases.Server`): Minimal APIs (`Endpoints/*Api.cs` + `*Handlers.cs`), validators, authorization handlers, `WorkflowHttpServiceClient` (the HTTP `ICasesWorkflowManager`). `AddCaseServer()` / `MapCases()` in `CaseServerFeatureExtensions.cs`. Refs: Indice.AspNetCore, Cases.Core.
- **Workflows** (`src/Indice.Features.Cases.Workflows`): Elsa 2.17 engine, Cases activities + bookmarks, `api/workflow-actions` endpoints, designer page. `AddCasesWorkflow()` / `UseCasesWorkflow()` in `CasesWorkflowFeatureExtensions.cs`. Refs **only** Indice.AspNetCore: it never references Cases.Core; it talks to the Server over HTTP with an NSwag-generated client (`Integrations/CasesManagerHttpClient.cs`, from `cases-management-api.nswag`) behind `ICasesManager`.
- **UI** (`src/Indice.Features.Cases.UI`): `UseCasesUI()` embeds the SPA (`browser/`), `CasesUIOptions : SpaUIOptions`. Refs: Indice.AspNetCore.EmbeddedUI (+ Cases.App in Debug).
- **App** (`src/Indice.Features.Cases.App`): Angular 22 back-office SPA (zone-based, Tailwind 4 + daisyUI 5, Lucide). Dynamic forms use **`@jsonforms/angular`** with custom Tailwind renderers in `src/app/shared/jsonforms/` (not `@ajsf`; ajsf appears only in comments). API client `core/services/cases-api.service.ts` is NSwag-generated (`cases-api.nswag`).
- **Tests**: `test/Indice.Features.Cases.AspNetCore.Tests` (csproj is `Indice.Features.Cases.Tests.csproj`). No Workflows tests.

## Domain model
- `DbCaseType`: a process definition: `Code`, `DataSchema` (JSON schema), `Layout`, `Config`, `Tags`, `CanCreateRoles`, `IsMenuItem`, grid configs; has `CheckpointTypes`, optional `Category`.
- `DbCheckpointType`: a named step of a case type; carries `CaseStatus Status` (Submitted/InProgress/Completed/Deleted) and `Private`. Code `Submitted` is mandatory.
- `DbCase`: an instance: `CaseTypeId`, `Owner` (`ContactMeta`), `GroupId`, `Metadata`, `Draft`, `Channel`, `Priority` (Urgent/Normal), `ReferenceNumber`, `RelationKey`, `AssignedTo`/`CreatedBy`/`CompletedBy` (`AuditMeta`); pointers `CheckpointId`/`PublicCheckpointId`, `DataId`/`PublicDataId`.
- `DbCheckpoint`: history row (case × checkpoint type, `CompletedDate`, `DueDate`). `DbCaseData`: versioned JSON payload. `DbCaseApproval`: `Approval` (Approve/Reject) + `Committed`.
- `DbComment`, `DbAttachment` (binary in `Data` or in an `IFileService`), `DbCaseAccessRule` (case/case-type/checkpoint-type × role/group/user × level), `DbNotificationSubscription`, `DbQuery` (saved filters), `DbCategory`.

## Main flows
1. **Create draft**: `POST {prefix}/my/cases` or `/manage/cases` → `MyCasesHandlers.CreateDraftCase` / `AdminCasesHandlers.CreateDraftAdminCase` → `BaseCaseService` (Core/Services/BaseCaseService.cs) inserts `DbCase{Draft=true}`, next `ReferenceNumber` from the DB sequence, then `Send(Message{CheckpointTypeName="Submitted"})`.
2. **Edit data**: `PUT .../cases/{id}` → `IMyCaseService.UpdateData` / `IAdminCaseService` → `BaseCaseMessageService.SendInternal` → validates against `DataSchema` (`ISchemaValidator`) → new `DbCaseData` version. Publishes `CaseMessageCreatedEvent` / `CaseMessageSentEvent`.
3. **Submit → workflow**: `POST .../cases/{id}/submit` → `Submit()` (MyCaseService.cs / AdminCaseService.cs) sets `Draft=false` → `CaseSubmittedEvent` → `Events/Handlers/StartWorkflowHandler.cs` → `ICasesWorkflowManager.StartWorkflowAsync` → HTTP `POST api/workflow-actions/start-workflow` (Workflows/Endpoints/WorkflowManagerHandler.cs).
4. **Back-office action**: `POST {prefix}/manage/cases/{id}/approve|assign|edit|trigger-action` (AdminWorkflowInvokerHandlers.cs) checks the bookmark role via `CasesRolesRequirement` → `WorkflowHttpServiceClient` → `api/workflow-actions/invoke/*` → `IAwait*Invoker` resumes the `AwaitApproval/Assignment/Edit/ActionBookmark`.
5. **Workflow writes back**: activities (Workflows/Activities/*.cs) call `ICasesManager` → `{prefix}/manage/workflow-integration/*` (Server/Endpoints/IntegrationHandlers.cs) → Core services. Checkpoint (= status) changes arrive here via `send-message` with `CheckpointTypeName` (`SendMessageActivity`).

## Where changes go
| To add… | Put it in | Follow this exemplar |
|---|---|---|
| an API endpoint | Server/Endpoints: `*Api.cs` (routes + auth) + `*Handlers.cs` (thin) + `Validators/` | src/Indice.Features.Cases.Server/Endpoints/AdminCategoriesApi.cs + AdminCategoriesHandlers.cs (also AdminCaseTypesHandlers.cs → ICaseTypeService) |
| an endpoint validator | Server/Endpoints/Validators | src/Indice.Features.Cases.Server/Endpoints/Validators/AdminCategoriesValidators.cs |
| an entity + EF configuration + migration | Core/Data/Models + Core/Data/Mappings + DbSet in CasesDbContext; **no migrations in repo**: ship upgrade SQL in Core/CHANGELOG.md | src/Indice.Features.Cases.Core/Data/Mappings/DbCategoryConfiguration.cs; SQL example under `[8.64.0]` in CHANGELOG |
| a service / business rule | Core/Services (+ interface in Services/Abstractions, `TryAddTransient` in CasesFeatureExtensions.cs) | src/Indice.Features.Cases.Core/Services/CategoryService.cs, CheckpointTypeService.cs |
| an event or event handler | Core/Events (implement `ICaseEvent`); handler registered with `AddCaseEventHandler<,>` | src/Indice.Features.Cases.Core/Events/Handlers/StartWorkflowHandler.cs |
| a workflow activity / bookmark | Workflows/Activities (derive `BaseCaseActivity`), Workflows/Bookmarks | src/Indice.Features.Cases.Workflows/Activities/AssignCaseToUserActivity.cs, Bookmarks/AwaitApprovalBookmark.cs |
| a workflow → cases call | IntegrationApi.cs + regenerate `cases-management-api.nswag` client, expose on `ICasesManager` | src/Indice.Features.Cases.Server/Endpoints/IntegrationApi.cs |
| an Angular page | src/Indice.Features.Cases.App/src/app/features/<area>/ + lazy route in app.routes.ts | src/Indice.Features.Cases.App/src/app/features/categories |
| an Angular API call | regenerate `core/services/cases-api.service.ts` from `cases-api.nswag` (do not hand-edit) | src/Indice.Features.Cases.App/src/app/core/services/cases-api.nswag |
| a UI string | Server/Resources/Cases.Ui.TranslationApi(.el).resx (served as `cases-i18n.{lang}.json`) | src/Indice.Features.Cases.App/src/app/shared/services/translated-toaster.service.ts (TS-side usage) |

## Tests
- xUnit + **NSubstitute** (Moq is referenced but the tests use `Substitute.For<>`).
- Real-DB tests: LocalDB `ConnectionStrings:CasesDb` per test + `EnsureCreatedAsync`/`EnsureDeletedAsync` via `IAsyncLifetime`: test/Indice.Features.Cases.AspNetCore.Tests/AdminDashboardServiceTests.cs.
- In-memory unit tests: test/Indice.Features.Cases.AspNetCore.Tests/CaseAttachmentFileServiceTests.cs. Validator tests: AddAccessRuleRequestValidationTests.cs. Seed helper: CasesDbContextTestExtensions.cs.
- AdminCaseServiceTests.cs / MyCaseServiceTests.cs / LayoutUiSchemaAdapterTests.cs contain skipped tests.
<!-- generated:end -->
## Product-specific conventions   <!-- review -->
- **Two engines, one HTTP seam**: Server ↔ Workflows only over HTTP with client-credentials tokens (clients `cases` / `workflow`), even in one process. Never add a ProjectReference from Workflows to Core; extend the integration API and regenerate the NSwag clients.
- **Elsa 2 forces Newtonsoft + MVC controllers** in Workflows (`AddElsaApiEndpointsInternal`) and Newtonsoft adapter converters in Core/Serialization: a sanctioned exception to the System.Text.Json / Minimal-API rules; don't spread it.
- **Status is data, not code**: a case's status is its current checkpoint type's `Status`; workflows (designer or code-first) choose checkpoints by code.
- **Authorization is requirement-based** (`RequireCasesAccess`, `RequireCasesRecordAccess`, `RequireCasesOwnershipAccess`), not named policies; the `CaseServerConstants.Policies` names are not wired to `AddPolicy`.
- `CasesCoreConstants` is internal but used by Server (InternalsVisibleTo); Workflows duplicates channel constants in `CasesWorkflowConstants`.
- Dev-only DB bootstrap: `CasesDbInitializerHostedService` runs `EnsureCreated` + seed in Development only; hosts own migrations.
