# Indice.AspNetCore · v8.64.1 · NuGet: Indice.AspNetCore
<!-- generated:start -->
**Depends on:** Indice.Services, Indice.EntityFrameworkCore (and transitively Indice.Common)
**Register:** à la carte, no single `AddX()`. Most used:
- `services.AddEndpointParameterFluentValidation(typeof(X).Assembly)`: `src/Indice.AspNetCore/Http/Validation/EndpointParameterValidationConfiguration.cs`
- `group.WithParameterValidation<TRequest>()` / `group.WithHandledException<BusinessException>()`: `src/Indice.AspNetCore/Http/Filters/ValidationFilter.cs`
- `services.AddTranslationGraph(o => ...)` / `AddTranslationsResource(...)` + `routes.MapTranslationGraph()`: `src/Indice.AspNetCore/Features/Translations/TranslationsGraphFeatureExtensions.cs`
- `services.AddLimitUpload(...)` + `endpoint.LimitUpload(bytes, ".pdf,.png")`: `Extensions/IServiceCollectionExtensions.cs`, `Http/Filters/LimitUploadFilter.cs`
- `routes.MapWebhooks("/webhooks")`: dispatches to a keyed `IWebhookHttpHandler` (registered by `Indice.Services` `AddWebhookServices<,>`): `Features/Webhooks/WebhooksEndpointExtensions.cs`
- `group.WithCacheTag(...)` (output-cache tags): `Http/Extensions/OutputCacheFilterExtensions.cs`. `endpoint.ValidateAntiforgery()`: `Http/Filters/AntiforgeryFilter.cs`
- OpenAPI (net9/net10 only): `services.AddOpenApi(name, o => o.AddDocumentInfo().AddClientCredentials())`, `endpoint.WithOpenApiSecurityRequirement("oauth2", scopes)`: `OpenApi/OpenApiExtensions.cs`, `OpenApi/OpenApiMetadataExtensions.cs`
- Swashbuckle helpers (net8 only): `SwaggerGenOptions.AddDoc/AddFluentValidationSupport/AddPolymorphism`: `Swagger/SwaggerConfig.cs`
- Security/infra: `AddSecurityHeaders()`/`UseSecurityHeaders()`, `AddCsp()`, `AddClientIpRestrinctions()`/`UseClientIpRestrictions()`, `UseRequestResponseLogging()`, `AddProxyForwardedHeaders(cfg)`, `AddDataProtectionAzure()`/`AddDataProtectionLocal()`, `AddRateLimiting(cfg, o => ...)`, `UseRobotsTxt(env)`
- Auth helpers: `AddScopeTransformation()`, `AddExternalProviderClaimsTransformation()` (`Security/ClaimsTransformation.cs`), `authBuilder.AddMock(...)` (tests), `httpClientBuilder.AddOnBehalfOfTokenHandler(...)` (token exchange, `Http/Client/OnBehalfOfHttpHandler.cs`)
- Mini-features: `AddAvatars()`+`MapAvatars()`, `AddRecaptcha(cfg)`+`MapRecaptcha()`, `AddSignalRProxy()`+`MapSignalRProxy()`, `AddMcpRegistry()`+`MapMcpRegistry()`
- Rendering: `AddMarkdown()` (`IMarkdownProcessor`), `AddHtmlRenderingEngineRazorMvc()` / `emailBuilder.WithMvcRazorRendering()`
**Options:**
- `TranslationsGraphOptions` (code-only): `DefaultTranslationsBaseName` (default `UiTranslations`), `DefaultTranslationsLocation` (entry assembly), `DefaultEndpointRoutePattern` (`/translations.{lang:culture}.json`), `AvailableLanguagesRoutePattern` (`/languages`), `ConfigureCachePolicy`, `ExcludeFromDescription`
- `LimitUploadOptions` (bound from the `IConfiguration` you pass): `DefaultMaxFileSizeBytes` (4 MB), `DefaultAllowedFileExtensions` (images), `EnableMagicByteValidation`, `AllowUnknownExtensions`
- `RateLimiterOptions` (section `"RateLimiter"`), `RecaptchaOptions` (`"Recaptcha"`), `SignalRProxyOptions` (`"SignalRProxy"`, `EndpointRoutePattern` default `/`), `McpRegistryOptions` (`"McpRegistry"`, `PathPrefix` default `/`), `ClientIpRestrictionOptions` (`"IpRestrictions"`)
- `AzureDataProtectionOptions`, `LocalDataProtectionOptions`, `RequestResponseLoggingOptions`, `SecurityHeadersPolicy`, `CSP`: configured by delegate
**Key types:**
- `IEndpointParameterValidator`: validation behind `WithParameterValidation`. The FluentValidation implementation is internal (`EndpointParameterFluentValidator`)
- `ValidationErrors.AddError(key, msg)`: builds the `IDictionary<string,string[]>` for `TypedResults.ValidationProblem`
- `BusinessException` (`Indice.Common`) → `WithHandledException` returns a 400 ValidationProblem with `code`
- `HttpContextExtensions.GetClientIpAddress()`, `UserAgent` (UA parsing), `CultureRouteConstraint` (`{lang:culture}`)
- `IDataProtectionEncryptor<T>`, `IMarkdownProcessor`, `AvatarGenerator`
- Tag helpers (`TagHelpers/`): `MdTagHelper`, `NonceTagHelper` (`csp-nonce`), `PaginationTagHelper`, `SortableTagHelper`, `SortByLinkTagHelper`, `NavLinkTagHelper`, `IfTagHelper` (`indice-if`). Imported by Identity.UI (`@addTagHelper *, Indice.AspNetCore`)
**Extension points:**
- `IEndpointParameterValidator`: swap the validation engine (registered with `TryAddScoped`)
- `ISignalRProxyUserIdResolver`, `ISignalRProxyGroupNameValidator`: who the caller is and which groups they may join (defaults: `DefaultSignalRProxyUserIdResolver`, `NoOpGroupNameValidator`)
- `IWebhookHttpHandler` (`Indice.Common`, keyed by provider name): verify and parse an inbound provider webhook for `MapWebhooks`
**Endpoints:** none by default. Opt-in groups: `MapTranslationGraph()` (per the options patterns), `MapWebhooks()` (`/webhooks/{provider}`, anonymous, GET+POST), `MapAvatars()` (`/avatar/...`), `MapRecaptcha()` (`/RecaptchaValidate`), `MapSignalRProxy()` (`{EndpointRoutePattern}/hubs/{hubName}/...`), `MapMcpRegistry()` (`{PathPrefix}/v0.1/servers...`), `MapProxyDebug()`
**Tests:** test/Indice.AspNetCore.Tests (helper Razor views: test/Indice.AspNetCore.Views). Translation and webhook endpoints are tested in test/Indice.Services.Tests (`TranslationEndpointTests.cs`, `WebhookIntegrationTests.cs`)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it in every feature library's Minimal-API layer: request validation, exception-to-Problem-Details mapping, OpenAPI metadata, upload limits, and the resx-to-JSON i18n endpoint for an SPA.
- Don't write your own endpoint filter for FluentValidation, your own `/i18n.json` endpoint, or your own upload-size/extension check. These exist here.
- Don't configure host-wide JSON, auth, CORS or Problem Details here. That is `Indice.AspNetCore.Builder` (host side).

## Usage (from real code)
```csharp
// Feature registration: register validators + the endpoint validator once per feature assembly.
services.AddEndpointParameterFluentValidation(typeof(WorkerEndpointsExtensions).Assembly);
// Endpoint declaration:
group.MapPost("queues/{queueName}/messages", WorkerDashboardHandlers.EnqueueMessage)
     .RequireAuthorization(WorkerPolicies.BeWorkersAdmin)
     .WithParameterValidation<EnqueueMessageRequest>()
     .WithName(nameof(WorkerDashboardHandlers.EnqueueMessage));
```
Sources: `src/Indice.Features.Workers.Server/WorkerEndpointsExtensions.cs`, `src/Indice.Features.Workers.Server/Endpoints/WorkerDashboardApi.cs`. Group-level exception mapping: `group.RequireAuthorization(...).WithHandledException<BusinessException>();` in `src/Indice.Features.Cases.Server/Endpoints/AdminAccessRulesApi.cs`. Translation graph: `src/Indice.Features.Cases.Server/CaseServerFeatureExtensions.cs`.

## Gotchas
- `WithParameterValidation` resolves `IEndpointParameterValidator` with `GetRequiredService` at request time. If nobody registered it, every validated call throws. Call `AddEndpointParameterFluentValidation(...)` in your feature's `Add*` and don't rely on the host. `AddMinimalApiDefaults()` scans only the **entry** assembly.
- Validation is opt-in **per parameter type**: `WithParameterValidation<T>()` checks only arguments whose type is exactly `T` (e.g. `List<T>` needs its own call).
- `WithHandledException<BusinessException>`: a `BusinessException` always maps to a **400** ValidationProblem, whatever `statusCode` you pass. Other exception types use `statusCode`.
- `AddTranslationGraph` copies its `Default*` values with last-writer-wins. When a second feature in the same host needs translations, use `AddTranslationsResource(...)` (see the `MapTranslations` doc in `src/Indice.Features.Identity.Server/Options/ExtendedEndpointOptions.cs`).
- Translation base name: on hosts that run `AddMinimalApiDefaults()` (`ResourcesPath = "Resources"`), pass the resx name **without** a `Resources.` prefix (e.g. `"Cases.Ui.TranslationApi"`). The prefix is added for you.
- Multi-TFM: `OpenApi/*` helpers compile only for net9.0/net10.0 (separate `*.net9.cs` files for net9), and `Swagger/*` (Swashbuckle) only for net8.0. Code that calls them must use the same `#if` split.
- `AddLimitUpload(IConfiguration)` binds the `IConfiguration` instance you pass, so pass the section (see open question).
- The OpenAPI helpers reach host config through `IConfiguration` (`General:Api` for `AddDocumentInfo`). Swagger UI at `/docs` is a host concern. Don't add it in a feature library.
