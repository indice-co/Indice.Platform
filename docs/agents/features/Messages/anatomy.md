# Messages anatomy · v8.64.1
<!-- generated:start -->
Product doc: docs/Messaging-Product.md (note the name: "Messaging"). Config section/connection string: `ConnectionStrings:MessagesDb`; EF schema `cmp`.

## Projects
- **Core** `src/Indice.Features.Messages.Core`: entities + `CampaignsDbContext` (file is misspelled `Data/CampaingsDbContext.cs`), per-entity services (`Services/`), validators (`Services/Validators/`), queue events (`Events/`), the real job logic (`Handlers/*Handler.cs`, `ICampaignJobHandler<TEvent>`), `NotificationsManager` (in-process send facade), Handlebars rendering (`Rendering/`). Refs: Indice.EntityFrameworkCore, Indice.Services.
- **AspNetCore** `src/Indice.Features.Messages.AspNetCore` (the server project; there is no `.Server`): `AddMessaging()`/`MapMessaging()`, Minimal API `Endpoints/*Api.cs` + `*Handlers.cs`, `Authorization/`, CSV import/export (`Csv/`), translations resx. Refs: Core, Indice.AspNetCore, Media.AspNetCore, Multitenancy.AspNetCore.
- **UI** `src/Indice.Features.Messages.UI`: `UseMessagesUI()` + `CampaignUIOptions`; embeds the SPA build from `browser/`. Refs: Indice.AspNetCore.EmbeddedUI (+ `.App` esproj in Debug only).
- **App** `src/Indice.Features.Messages.App`: Angular 22 SPA (`@indice/ng-auth`), NSwag clients in `src/app/core/services/`.
- **Worker** `src/Indice.Features.Messages.Worker`: Quartz in-process worker (`AddMessageJobs()` on `WorkerHostBuilder`, `UseEventDispatcherHosting()` for the API host). Thin `Handlers/*JobHandler.cs` delegate to Core handlers via `MessageJobHandlerFactory`. Refs: Core, Indice.Hosting.
- **Worker.Azure** `src/Indice.Features.Messages.Worker.Azure`: Azure Functions isolated worker (`AddMessageFunctions()`), `QueueTriggers.cs`, `ServiceBusTriggers.cs`, `CronTriggers.cs`; same Core handlers. Refs: Core, Indice.Services, Multitenancy.Worker.Azure (no source usage found ?).

## Domain model
- `DbCampaign` (audited): title, `Content` (per-channel `MessageContentDictionary`), `MessageChannelKind` flags, `Published` bool, `IsGlobal`, `ActivePeriod`, `IgnoreUserPreferences`, `RecipientCount`; FK → `DbMessageType`, `DbDistributionList`, `DbAttachment`.
- `DbMessage`: one per (campaign, recipient) inbox row; `IsRead`/`ReadDate`, `IsDeleted`/`DeleteDate`; FK → campaign, optional contact.
- `DbMessageEvent`: append-only analytics log (`Type` = `MessageEventType` name, `Channel`, `Recipient`, `Success`).
- `DbContact` ↔ `DbDistributionList` via `DbDistributionListContact` (`Unsubscribed` flag). `DbDistributionList.SystemGenerated`, `ContactCount`.
- `DbContactPreference` (per `RecipientId`: locale, `ConsentCommercial`, `DefaultChannels`) → `DbContactCommunicationOption` (per message type, `ContactChannelKind`).
- `DbTemplate` (audited, `TemplateType`: Full/Partial/Layout, unique `Alias`), `DbMessageType` (`MessageTypeClassification`, unique `Alias`), `DbMessageSender` (per channel, one `IsDefault`), `DbAttachment`, `DbHit` (CTA click).
- Enums: `MessageChannelKind` [Flags] None/Inbox/PushNotification/Email/SMS · `ContactChannelKind` [Flags] Any/Email/SMS/PushNotification · `MessageEventType` Created/Sent/UnRead/Read/Opened/Deleted/Delivered.

## Main flows
1. **Create campaign** → `CampaignsHandlers.CreateCampaign` → `NotificationsManager.CreateCampaignInternal` (creates system-generated list if none, attachments ≤3, template merge) → `CampaignService.Create` → raises `CampaignCreatedEvent` on queue `campaign-created` via keyed `IEventDispatcher` (`KeyedServiceNames.EventDispatcherServiceKey`). Same path for `POST send` (`SendHandlers.SendCampaign`).
2. **Fan-out** → `CampaignCreatedHandler.Process` (Core/Handlers): global + push ⇒ one broadcast `SendPushNotificationEvent`; global + inbox + published ⇒ `IInboxNotifier.NotifyAllAsync`; non-global ⇒ one `ResolveMessageEvent` per list contact (`campaign-resolve-message`) and `SetRecipientCount` when published.
3. **Resolve + dispatch** → `ResolveMessageHandler.Process`: refresh contact via `IContactResolver.Patch` when older than `ContactRetainPeriodInDays`; stop if unpublished; Handlebars-render content; `MessageService.Create` (DbMessage); `Contact.GetAvailableChannels(...)` (Core/Models/Contact.cs) decides channels; logs `Created` events; raises `SendPushNotificationEvent`/`SendEmailEvent`/`SendSmsEvent` scheduled at `ActivePeriod.From`.
4. **Deliver** → `SendEmailHandler`/`SendSmsHandler`/`SendPushNotificationHandler` (Core/Handlers) call `IEmailService`/`ISmsService`/`IPushNotificationService` (Indice.Services) and enqueue a `Sent` event (`Success` true/false) on `MessageEventQueue` → `MessageEventHostedServcie` persists `DbMessageEvent`.
5. **Publish draft** → `PUT campaigns/{id}/publish` → `CampaignService.Publish` (guard: not already published) → re-raises `CampaignCreatedEvent` → flows 2-4.
6. **Inbox** → `MyMessagesApi` (`my/messages…`) → `MessageService` mark read/unread/deleted (inbox id = campaign id; global campaigns lazily materialise a `DbMessage`) → `Read`/`UnRead`/`Deleted` events. Bulk read/unread go through queues `my-messages-mark-all-read|unread`.

## Where changes go
| To add… | Put it in | Follow this exemplar |
|---|---|---|
| an API endpoint | AspNetCore/Endpoints (`*Api.cs` + `*Handlers.cs`), map in `MessageEndpointExtensions.cs` | src/Indice.Features.Messages.AspNetCore/Endpoints/MessageTypesApi.cs + MessageTypesHandlers.cs |
| an entity + EF configuration + migration | Core/Data/Models + Core/Data/Mappings, `DbSet` in `CampaingsDbContext.cs`; no migrations in repo: ship a SQL script in Core/CHANGELOG.md | src/Indice.Features.Messages.Core/Data/Models/DbMessageSender.cs + Data/Mappings/DbMessageSenderMap.cs |
| a service / business rule | Core/Services (+ interface in Services/Abstractions, register in `AddCampaignCore` and worker `AddCoreServices`) | src/Indice.Features.Messages.Core/Services/MessageTypeService.cs |
| a request validator | Core/Services/Validators | src/Indice.Features.Messages.Core/Services/Validators/CreateMessageTypeRequestValidator.cs |
| a queue event or job handler | Core/Events + Core/Handlers (`ICampaignJobHandler<T>`) + `EventNames` const + Worker job + Worker.Azure trigger | src/Indice.Features.Messages.Core/Handlers/SendSmsHandler.cs, Worker/Handlers/SendSmsJobHandler.cs, Worker.Azure/QueueTriggers.cs |
| a delivery provider option | Worker/WorkerHostBuilderExtensions.cs and Worker.Azure/HostBuilderExtensions.cs (`Use*` on options) | `UseSmsServiceVonage` in both files |
| an Angular page | src/Indice.Features.Messages.App/src/app/features/<area>/ + `<area>.routes.ts`, wired in app.routes.ts | src/Indice.Features.Messages.App/src/app/features/message-types/ |
| an Angular API call | regenerate NSwag client from `messages-api.nswag`; don't hand-edit | src/Indice.Features.Messages.App/src/app/core/services/messages-api.service.ts |
| a SPA config token | `CampaignUIOptions` ctor `ConfigureIndexParameters` + App `core/models/settings.ts` | src/Indice.Features.Messages.UI/CampaignUIOptions.cs (`InboxHubUrl`) |

## Tests
`test/Indice.Features.Messages.Tests` (xUnit, refs AspNetCore only). Real-DB pattern: `IAsyncLifetime` + LocalDB `ConnectionStrings:MessagesDb` + `EnsureCreatedAsync`/`EnsureDeletedAsync` — exemplar `CampaignDatabaseCleanUpTests.cs`, also `DeliveryMetricsTests.cs`, `ChannelMetricsTests.cs`, `RecipientCountTests.cs`. HTTP-level: `MessagesIntegrationTests.cs` (TestServer + `AddMessaging`/`MapMessaging`, `Mocks/MockContactResolver.cs`, `Security/DummyPrincipals.cs`). Validators: `CampaignRequestValidatorTests.cs`. Media library tests also live here (`MediaLibraryTests.cs`).
<!-- generated:end -->
## Product-specific conventions   <!-- review -->
- Queue-driven pipeline via keyed `IEventDispatcher`, **not** `IPlatformEventService` (no usage found in Messages).
- Real logic lives in Core `Handlers/`; Worker and Worker.Azure only adapt triggers → `MessageJobHandlerFactory.CreateFor<T>()`. New events need a job in **both** workers.
- No EF migrations in the repo; schema changes are documented as T-SQL in `src/Indice.Features.Messages.Core/CHANGELOG.md` (default schema `cmp`). Dev hosts get `EnsureCreatedAsync` from `DbInitializerHostedService` (Development only).
- Custom options pattern: `MessageEndpointOptions` fans out to `MessageManagementOptions` + `MessageInboxOptions`; options carry `Services` so `Use*` extensions register dependencies.
- `NotificationsManager` is the in-process API for other code to send messages without HTTP.
