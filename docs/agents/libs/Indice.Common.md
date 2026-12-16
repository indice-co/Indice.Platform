# Indice.Common · v8.64.1 · NuGet: Indice.Common
<!-- generated:start -->
**Depends on:** none (bottom of the stack; only Polly + `Microsoft.Extensions.*` abstractions)
**Register:** `services.AddDefaultPlatformEventService()` / `AddBackgroundPlatformEventService(o => ...)`, `AddMagicBytesValidator()`, `AddZoneInfoProvider()`, `AddDecorator<TService,TDecorator>()`, and the `Add*Noop()` fallbacks (`AddEmailServiceNoop`, `AddSmsServiceNoop`, `AddPushNotificationServiceNoop`, `AddFileServiceNoop`, `AddLockManagerNoop`, `AddEventDispatcherNoop`, `AddHtmlRenderingEngineNoop`) — all in `src/Indice.Common/Extensions/IServiceCollectionExtensions.cs` (namespace `Microsoft.Extensions.DependencyInjection`)
**Options:** `BackgroundPlatformEventServiceQueueOptions` (code-only): `QueueChannelCapacity` (100), `DequeueBatchSize` (10), `DequeueTimeoutInMilliseconds` (1000). Settings POCOs bound by Indice.Services: `EmailServiceSettings` (section `"Email"`), `SmsServiceSettings` (section `"Sms"`)
**Key types:**
- `Indice.Types` — `ResultSet<T>` / `ResultSet<T,TSummary>` (`Count` + `Items`), `ListOptions` / `ListOptions<TFilter>` (`Page`, `Size`, `Sort`, `Search`, `Filter`), `FilterClause` (`member::op::(type)value`), `SortByClause`, `ResultSetExtensions.ToResultSet(...)`, `BusinessException` (`Code`, `Errors`), value types `PhoneNumber`, `Base64Id`, `GuidOrAlias`, `GeoPoint`, `Period`, `TranslationDictionary<T>`, `ConnectionString`
- `Indice.Serialization` — `JsonSerializerOptionDefaults.GetDefaultSettings(encoder?)` (camelCase, ignore nulls, case-insensitive, string enums, TypeConverter/ValueTuple/inferred-object converters); opt-in converters `JsonPolymorphicConverterFactory<T>`, `JsonStringArrayEnumFlagsConverterFactory`, `JsonUtcDateTimeConverter`, `JsonString{Int32,Decimal,Double,Boolean}Converter`
- `Indice.Events` — `IPlatformEvent`, `IPlatformEventService.Publish(event)`, `IPlatformEventHandler<TEvent>.Handle(event, PlatformEventArgs)`
- `Indice.Services` — abstractions `IEmailService`, `ISmsService` + `ISmsServiceFactory`, `IPushNotificationService` + `IPushNotificationServiceFactory`, `IFileService` + `IFileServiceFactory`, `IEventDispatcher` + `IEventDispatcherFactory`, `ILockManager`/`ILockLease`, `IHtmlRenderingEngine`, `IMagicBytesValidator`, `IZoneInfoProvider`, `IWebhookHandler`/`IWebhookHttpHandler`; builders `EmailMessageBuilder`, `PushNotificationMessageBuilder`
- `Indice.Security` — `ClaimsPrincipalExtensions` (`FindSubjectId`, `IsAdmin`, `IsSystemClient`, `HasScope`, ...), `BasicClaimTypes`, `BasicRoleNames`, `StandardScopeNames`, `ITenant`, `Rfc6238AuthenticationService`
- `Indice.Extensions` — `StringExtensions` (`ToKebabCase`, `Unidecode`, `RemoveDiacritics`, `ToSha256Hex`, `Truncate`), `JsonExtensions.ToObject<T>`, `DateTimeExtensions`, `UrlExtensions` (base64-url), `FileExtensions` (`GetMimeType`, `ToFileSize`)
- Misc — `Indice.Validation.TaxCodeValidator`, `Indice.Text.Greeklish`, `Indice.Localization.TemporaryCulture`, `Indice.Configuration.TextSizePresets`
**Extension points:**
- `IPlatformEventHandler<TEvent>` — react to an in-process platform event (register with `AddPlatformEventHandler<,>()` from Indice.Services)
- `IEmailService` / `ISmsService` / `IPushNotificationService` / `IFileService` / `ILockManager` / `IEventDispatcher` — substrates; real implementations live in Indice.Services (and `LockManagerRelational` / `EventDispatcherHosting` in Indice.Hosting)
- `IHtmlRenderingEngine` — email template rendering (`HtmlRenderingEngineMvcRazor` in Indice.AspNetCore)
- `TotpServiceBase` — base for TOTP delivery services (subclassed by Identity's `TotpServiceUser<TUser>`, `TotpServiceSecurityToken`)
- `IZoneInfoProvider` — time-zone list (`AddZoneInfoProvider<T>()`); `IWebhookHandler` — consume provider delivery webhooks
**Endpoints:** none
**Tests:** test/Indice.Common.Tests (JSON converters, `ListOptions`, `SortByClause`, value types, `MagicBytesValidator`)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| JSON options in new code | `JsonSerializerOptionDefaults.GetDefaultSettings()` | a hand-rolled `JsonSerializerOptions` / Newtonsoft |
| A paged list response | `ResultSet<T>` + `ListOptions` (`ToResultSetAsync` from Indice.EntityFrameworkCore for EF) | `List<T>`, a custom paging DTO, a `Result<T>` monad |
| Query-string filters/sorting | `FilterClause`, `SortByClause`, `ListOptions<TFilter>` | ad-hoc filter string parsing |
| Decoupling features in-process | `IPlatformEventService.Publish` + `IPlatformEventHandler<T>` | direct cross-feature calls, MediatR-style bus |
| Cross-process / queued events | `IEventDispatcher` (implementations in Indice.Services / Indice.Hosting) | `IPlatformEventService` (in-process only, not durable) |
| Reading the current user | `ClaimsPrincipalExtensions.FindSubjectId()` etc. | `FindFirst("sub")` string lookups |
| Validating uploaded file content | `IMagicBytesValidator` | extension-only checks |
| Test doubles for substrates | `Add*Noop()` | mocking `IEmailService` & co. |

Don't use for concrete providers (SMTP, Azure Blob, Twilio, …) — that is Indice.Services.

## Usage (from real code)
```csharp
services.AddDefaultPlatformEventService();
services.AddPlatformEventHandler<UserCreatedEvent, UserCreatedAssetionHanbdler>(); // from Indice.Services
_serviceProvider = services.BuildServiceProvider();
```
— source: test/Indice.Features.Identity.Tests/UserHandlersTests.cs
```csharp
services.AddSmsServiceNoop();
services.AddDefaultPlatformEventService();
services.TryAddPlatformEventHandler<CaseSubmittedEvent, StartWorkflowHandler>();
```
— source: src/Indice.Features.Cases.Core/CasesFeatureExtensions.cs

## Gotchas
- Event *service* registration lives here, but `AddPlatformEventHandler<,>` / `TryAddPlatformEventHandler<,>` live in **Indice.Services** (`IServiceCollectionExtensions.cs`).
- `AddDefaultPlatformEventService` runs handlers synchronously inside the request; `AddBackgroundPlatformEventService` queues to a bounded channel drained by `BackgroundPlatformEventHostedService`. Both use `TryAdd`, so the first one registered wins.
- `PlatformEventArgs.ThrowOnError` lets a handler exception break the publisher's flow; leave it off unless you mean it.
- `GetDefaultSettings()` does **not** add `JsonUtcDateTimeConverter`, `JsonStringArrayEnumFlagsConverterFactory` or `JsonPolymorphicConverterFactory<T>` — add them explicitly when needed.
- `Add*Noop()` all use `TryAdd*`, so they are safe fallbacks: a real provider registered earlier is kept.
- `DefaultEventDispatcherFactory.Create(name)` silently returns an `EventDispatcherNoop` when no keyed dispatcher exists.
- `ResultSetExtensions.ToResultSet(IQueryable, ...)` is synchronous; for EF queries use `ToResultSetAsync` (Indice.EntityFrameworkCore).
- `BasicRoleNames` holds product role names (`CasesManager`, `CampaignManager`, `AgentsAdmin`, `WorkersAdmin`, `AdminUI*`): reuse them rather than new string literals.
