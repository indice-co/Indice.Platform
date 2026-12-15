# Indice.Services · v8.64.1 · NuGet: Indice.Services
<!-- generated:start -->
**Depends on:** Indice.Common
**Register:** all extensions on `IServiceCollection` (namespace `Microsoft.Extensions.DependencyInjection`) in `src/Indice.Services/Extensions/IServiceCollectionExtensions.cs` unless noted:
- Email: `AddEmailService(configuration)` (reads `Email:Provider`) or `AddEmailServiceSmtp|SparkPost|SendGrid|Brevo|WeMail|AzureCommunicationServices(configuration)`; returns `EmailServiceBuilder` → `.WithHtmlRenderingEngine<T>()`
- SMS: `AddSmsService(configuration)` (reads `Sms:Provider`) or `AddSmsServiceYubotoOmni|YubotoOmniViber|Vonage|Twilio|SmsUp|Apifon|ApifonIM|KapaTEL|OmniMessaging(configuration[, configure])`
- Push: `AddPushNotificationServiceAzure([name,] (sp, o) => ...)`
- Files: `AddFiles(b => b.AddAzureStorage|AddFileSystem|AddFilesInMemory(name, ...))` (keyed, + `IFileServiceFactory`) or unkeyed `AddFilesAzure|AddFilesLocal|AddFilesInMemory()` — `src/Indice.Services/Extensions/IServiceCollectionFileExtensions.cs`
- Queued events: `AddEventDispatcherAzure([name,] (sp, o) => ...)`, `AddEventDispatcherAzureServiceBus([name,] ...)`, `AddEventDispatcherInMemory()`
- Locks: `AddLockManagerAzure((sp, o) => ...)`, `AddLockManagerInMemory()`
- Platform events: `AddPlatformEventHandler<TEvent,THandler>()`, `TryAddPlatformEventHandler<TEvent,THandler>()`
- Webhooks: `AddSmsWebhooks<THandler>(configuration)`, `AddEmailWebhooks<THandler>(configuration)`, `AddWebhookServices<THandler,THttpHandler>(configuration, providerName)`
- Misc: `AddGeneralSettings(configuration)`, `AddSignalRProxyCoreServices(o => ...)` (`IServiceCollectionSignalRExtensions.cs`)
**Options:**
- `EmailServiceSettings` (`"Email"`, `Provider` comma list, default `Smtp`); per-provider sections `"SendGrid"`, `"SparkPost"`, `"Brevo"`, `"WeMail"`, `"AzureCommunicationServices"`
- `SmsServiceSettings` and provider subclasses (`"Sms"`): `Provider` (required, comma list), `ApiKey`, `Sender`, `SenderName`, `TestMode`, `CallbackUrl`
- `PushNotificationAzureOptions` (`"PushNotifications"` or conn string `PushNotificationsConnection`): `ConnectionString`, `NotificationHubPath`, `SilentNotifications`
- `FileServiceAzureOptions` (code): `ConnectionStringName` (`StorageConnection`), `ContainerName` (defaults to environment name); `FileServiceLocalOptions.Path` (`App_Data`)
- `EventDispatcherAzureOptions` / `EventDispatcherAzureServiceBusOptions` (code): `ConnectionStringName` (`StorageConnection` / `ServiceBusConnection`), `Enabled`, `UseCompression`, `EnvironmentName`, `CreateQueueIfNotExists` (SB)
- `LockManagerAzureOptions` (code): `ConnectionStringName` (`StorageConnection`), `EnvironmentName`
- `WebhooksSettings` (`"Webhooks"`): `Enabled` (false), `ChannelCapacity` (100); `GeneralSettings` (`"General"`), `ProxyOptions` (`"Proxy"`) read via `IConfigurationExtensions`
**Key types:**
- `IEmailService` → `EmailServiceSmtp`, `EmailServiceSendGrid`, `EmailServiceSparkPost`, `EmailServiceBrevo`, `EmailServiceWeMail`, `EmailServiceAzureCommunicationServices` (Noop in Common; no InMemory)
- `ISmsService` → `SmsServiceYubotoOmni`, `SmsServiceYubotoOmniViber`, `SmsServiceVonage`, `SmsServiceTwilio`, `SmsServiceSmsUp`, `SmsServiceApifon`, `SmsServiceApifonIM`, `SmsServiceKapaTEL`, `SmsServiceOmniMessaging` (`SmsServiceYuboto` is `[Obsolete]`)
- `IFileService` → `FileServiceAzureStorage`, `FileServiceLocal`, `FileServiceInMemory`
- `IEventDispatcher` → `EventDispatcherAzure` (Storage Queue), `EventDispatcherAzureServiceBus`, `EventDispatcherInMemory`
- `ILockManager` → `LockManagerAzure` (blob leases), `LockManagerInMemory`; `IPushNotificationService` → `PushNotificationServiceAzure`
- `IWebhookHttpHandler` per provider (`SendGridWebhookHttpHandler`, `TwilioWebhookHttpHandler`, `SmsUpWebhookHttpHandler`, …) + hosted `WebhookEventSink` (Common)
- `AzureClientFactory` (conn string or managed identity), `IConfigurationExtensions` (`GetAuthority`, `GetHost`, `GetEndpoint`, `GetSmsProviders`, `UseMockServices`…), `IDistributedCacheExtensions.TryGetAndSetAsync<T>`, `Envelope<T>`
**Extension points:** `IWebhookHandler` — consume delivery-status `WebhookEvent`s (pass as `THandler`); `IWebhookHttpHandler` — add a provider parser; `IHtmlRenderingEngine` — via `.WithHtmlRenderingEngine<T>()`
**Endpoints:** none here; `app.MapWebhooks()` (POST `/webhooks/{provider}`) and `MapSignalRProxy()` live in Indice.AspNetCore
**Tests:** test/Indice.Services.Tests
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use to send email/SMS/push, store files, take a distributed lock or enqueue a cross-process event — never call a provider SDK or `HttpClient` directly from a feature.
- Features take a *keyed* registration (`AddFiles(b => b.AddAzureStorage(key, ...))`, `AddEventDispatcherAzure(key, ...)`) and wrap it in a `Use*()` on their own options.
- Tests: prefer `AddFilesInMemory()`, `AddLockManagerInMemory()`, `AddEventDispatcherInMemory()` or Common's `Add*Noop()` over mocks.
- In-process domain events go through `IPlatformEventService` (Common), not `IEventDispatcher`.

## Usage (from real code)
```csharp
void defaultConfigureAction(FileServiceAzureOptions azureOptions) {
    azureOptions.ContainerName = string.IsNullOrEmpty(azureOptions.ContainerName) ? "cases" : $"{azureOptions.ContainerName}-cases";
    configure?.Invoke(azureOptions);
}
options.Services.AddFiles(builder => builder.AddAzureStorage(CasesCoreConstants.FileServiceKey, defaultConfigureAction));
```
— source: src/Indice.Features.Cases.Core/CasesFeatureExtensions.cs (`UseFileServiceAzure`); tests: `services.AddFiles(builder => builder.AddFilesInMemory(CasesCoreConstants.FileServiceKey))` in test/Indice.Features.Cases.AspNetCore.Tests/CaseAttachmentFileServiceTests.cs. Email/SMS: `options.Services.AddEmailService(configuration)` in src/Indice.Features.Messages.Worker/WorkerHostBuilderExtensions.cs.

## Gotchas
- `Sms:Provider` is required (`GetSmsProviders` throws); an unknown value registers **nothing**. An unknown `Email:Provider` silently falls back to `EmailServiceNoop`.
- `AddFilesNoop()` actually registers `FileServiceInMemory` (Common's `AddFileServiceNoop()` is the real no-op).
- `AddFilesAzure` defaults `ContainerName` to the host environment name; features suffix it (e.g. `{env}-cases`).
- Webhook services register only when `Webhooks:Enabled=true`; `AddSmsWebhooks`/`AddEmailWebhooks` pick the *first* configured provider; also call `app.MapWebhooks()`.
- Provider `Add*` methods use `AddTransient` (not `TryAdd`): later registrations win on single resolve; multiple providers coexist for `ISmsServiceFactory.Create(channel)`.
- README snippets drift from code: `AddEventDispatcherAzure(configuration)`, `AddLockManagerAzure(configuration)`, `AddSignalRProxyServices(...)` and the 1-arg `AddWebhookServices` don't exist — trust the signatures above.
