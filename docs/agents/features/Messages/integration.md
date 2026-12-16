# Messages integration · v8.64.1 · NuGet: Indice.Features.Messages.Core, Indice.Features.Messages.AspNetCore, Indice.Features.Messages.UI, Indice.Features.Messages.Worker, Indice.Features.Messages.Worker.Azure
<!-- generated:start -->
## Minimal host setup
API host (from test/Indice.Features.Messages.Tests/MessagesIntegrationTests.cs; production shape in docs/Messaging-Product.md §4.3):
```csharp
services.AddMessaging(options => {
    options.PathPrefix = "api";
    options.ConfigureDbContext = (sp, db) => db.UseSqlServer(configuration.GetConnectionString("MessagesDb"));
    options.DatabaseSchema = "cmp";
    options.RequiredScope = MessagesApi.Scope;
    options.UseFilesLocal();                          // or UseFilesAzure()
    options.UseContactResolver<MockContactResolver>(); // or UseIdentityContactResolver(o => ...)
});
app.UseEndpoints(e => e.MapMessaging());
```
Pick **one** dispatcher on the API options: `UseEventDispatcherAzure()` / `UseEventDispatcherAzureServiceBus()` (Core/AspNetCore) or `UseEventDispatcherHosting()` (Worker package, in-process Quartz). Without one, `AddEventDispatcherNoop()` is used and nothing is delivered.
Workers (same Core handlers; never run both against one queue):
- Azure Functions: `builder.AddMessageFunctions(o => o.UseEventDispatcherAzure().UseFilesAzure().UseEmailService(cfg).UseSmsService(cfg).UsePushNotificationServiceAzure())`; add `.WithServiceBusTriggers()` for Service Bus (Storage-queue triggers are the default) — src/Indice.Features.Messages.Worker.Azure/HostBuilderExtensions.cs.
- Quartz: `services.AddWorkerHost(...).AddMessageJobs(o => ...)` — src/Indice.Features.Messages.Worker/WorkerHostBuilderExtensions.cs. No consumer of `AddMessageJobs` exists in this repo.
Split surfaces: `AddMessageManagement()`+`MapMessagingManagement()` or `AddMessageInbox()`+`MapMessagingInbox()`.

## Options
- `MessageEndpointOptions` (code-only, no config section; Core/MessageEndpointOptions.cs): `PathPrefix` ("/"), `ConfigureDbContext` (default SQL Server `ConnectionStrings:MessagesDb` — the XML doc's `CampaignsDbConnection` is stale), `DatabaseSchema` ("cmp"), `RequiredScope` ("messages"), `UserClaimType` ("sub"), `InboxGroupName` ("my"), `ManagementGroupName` ("messages"), `FileUploadLimit` (6 MB), `MapTranslations` (true), `AnalyticsOptions.Enabled` (true).
- `MessageManagementOptions` / `MessageInboxOptions`: subsets of the above, registered with `services.Configure<>` for `IOptions<>` injection.
- `MessageJobsOptions` (Quartz) / `MessageOptions` (Functions), both `: MessageWorkerOptions`: `ContactRetainPeriodInDays` (1), `DatabaseCleanUpOptions` (`Enabled` false, `RetentionDaysForInbox` 180, `RetentionDaysForOther` 120, `DeletionBatchSize` 10), `ConfigureDbContext`, `DatabaseSchema`. Quartz adds `QueuePollingInterval`, `QueueMaxPollingInterval`, `DatabaseCleanUpCronExpression` ("0 0 2 * * ?"). Functions read cron from `%MessageJobsOptions:DatabaseCleanUpCronExpression%`.
- `ContactResolverIdentityOptions`: `BaseAddress`, `ClientId`, `ClientSecret` (required for `UseIdentityContactResolver`), `ClaimsToResolve`.
- `MessageEventDispatcherAzureOptions`: `ConnectionStringName`, `EnvironmentName`, `Enabled`, `ClaimsPrincipalSelector`, `TenantIdSelector`, `QueueMessageEncoding`.
- `MessageInboxNotificationOptions`: `HubName` ("messaging"), `MethodName` ("inboxMessageCreated"), `NotifyGlobalMessages` (true).
- Connection strings used: `MessagesDb`, `StorageConnection` / `ServiceBusConnection` (Functions triggers), `SignalR` (inbox notifier).

## Extension points
- `IContactResolver` (Core/Services/Abstractions): source of contact data + preferences. Register `options.UseContactResolver<T>()` or `UseIdentityContactResolver(...)` on API **and** worker options. Default `ContactResolverNoop`.
- `IInboxNotifier`: real-time inbox push. `UseInboxSignalRNotifications()` (API/worker options) or `services.AddMessageInboxNotifier<T>()`. Default `InboxNotifierNoop`.
- `ICampaignJobHandler<TEvent>`: replace a pipeline step; registered with `TryAddTransient`, so register yours first.
- Delivery providers (Indice.Services): `UseEmailService(cfg)` (`Email:Provider`), `UseEmailServiceSmtp|SparkPost|SendGrid|Brevo|WeMail`, `UseSmsService(cfg)`, `UseSmsServiceApifon|YubotoOmni|YubotoOmniViber|Vonage` (+ `SmsUp` Quartz only; `Twilio`, `ApifonIM` Functions only), `UsePushNotificationServiceAzure()`.
- `IFileService` for attachments: `UseFilesLocal()` / `UseFilesAzure()` (keyed `KeyedServiceNames.FileServiceKey`; container suffix `-messaging`).
- `IPartialTemplateResolverFactory` (Handlebars partials per channel), `IUserNameAccessor` (audit user name).
- In-process sending: inject `NotificationsManager` (`SendMessageToRecipient(s)`, `CreateCampaign`).

## Events
Queue events (Core/Events, names in `EventNames`), raised through keyed `IEventDispatcher`, consumed by both workers: `CampaignCreatedEvent` (`campaign-created`), `ResolveMessageEvent` (`campaign-resolve-message`), `SendPushNotificationEvent`, `SendEmailEvent`, `SendSmsEvent` (`campaign-send-*`), `MarkMessagesReadEvent` / `MarkMessagesUnreadEvent` (`my-messages-mark-all-read|unread`), `MergeContactsEvent` (`contacts-merge`), `MessagingDatabaseCleanUpTimerEvent` (cron). Messages publishes no `IPlatformEventService` events and consumes none.
Delivery webhooks: Indice.Services providers + `MapWebhooks()` / `IWebhookHandler` (Indice.Common) exist, but Messages implements no `IWebhookHandler`; `MessageEventType.Delivered` is never written. Delivery analytics (`GET analytics/delivery`) count `Sent` events by `Success`.

## Authorization
- Scheme `MessagesApi.AuthenticationScheme` ("Bearer"). Scopes: `MessagesApi.Scope` "messages" (management), `MessagesApi.SendScope` "messages:send".
- Management groups (`campaigns`, `contacts`, `distribution-lists`, `message-senders`, `message-types`, `templates`, `analytics`): authenticated + `RequireCampaignsManagement()` (`BeCampaignManagerRequirement`: system client, admin, or role `BasicRoleNames.CampaignManager`) + scope claim.
- Policy `MessagesApi.Policies.BeCampaignManager` via `AddCampaignsManagementPolicy()`; with `UseMultiTenancy(accessLevel)` it is replaced by `AddMultitenantCampaignsManagementPolicy()` (`RequireTenantMembership`). `MessagesApi.Policies.HaveMessagesScope` is declared but unused.
- `POST {prefix}/send`: `RequireCanSendMessage()` — `messages:send` scope, or `messages` scope + admin/CampaignManager.
- Inbox `my/messages*`, `my/preferences`, `messages/types`: authenticated user only. Anonymous: `campaigns/attachments/{fileGuid}.{format}`, `messages/attachments/{fileGuid}.{format}`, `_tracking/messages/cta/{trackingCode}`.

## Embedding the UI
`app.UseMessagesUI(o => ...)` (src/Indice.Features.Messages.UI/CampaignsUIMiddlewareExtensions.cs). `CampaignUIOptions : SpaUIOptions` defaults: `ClientId` "messaging-ui", `Scope` "offline_access messages media". Index tokens: `%(EnableMediaLibrary)` (false), `%(MaxFileSize)` (10 MB), `%(AcceptableFileExtensions)` (".png, .jpg, .gif, .webp" — media-library uploads only; CSV import components hard-code `accept=".csv,text/csv"`, keep it so), `%(EnableInbox)` (true), `%(InboxHubUrl)` (needs `MapSignalRProxy()` + hub in `SignalRProxy:AllowedHubs`). Media library UI also needs `options.UseMediaLibrary()` on the API and `MapMediaLibrary()`.

## Dependencies on other products
- Identity: none at compile time. `ContactResolverIdentity` calls an Identity server over HTTP (`connect/token` with scope `identity identity:users`, `GET api/users`, `GET api/users/{id}`) — string-coupled to Identity.Server's users API; opt-in via `UseIdentityContactResolver`.
- Cross-cutting (not products): Media.AspNetCore (`UseMediaLibrary`, `MediaBaseHrefResolver`, `MediaDbContext` init), Multitenancy.AspNetCore (`UseMultiTenancy`), Multitenancy.Worker.Azure (referenced by Worker.Azure).
<!-- generated:end -->
## Breaking-change notes   <!-- review -->
- 8.64.0: `Campaign.RecipientCount`, `DistributionList.ContactCount` columns + inbox notifier; run the T-SQL in src/Indice.Features.Messages.Core/CHANGELOG.md.
- 8.50.0: `MapTranslations` option (UI CHANGELOG). Older schema changes (aliases, rc16) are SQL scripts in src/Indice.Features.Messages.AspNetCore/CHANGELOG.md.
