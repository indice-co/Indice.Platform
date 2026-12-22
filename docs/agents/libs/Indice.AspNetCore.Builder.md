# Indice.AspNetCore.Builder · v8.64.1 · NuGet: Indice.AspNetCore.Builder
<!-- generated:start -->
**Depends on:** Indice.AspNetCore (and transitively Indice.Services, Indice.EntityFrameworkCore, Indice.Common)
**Register:** host-side only (`Program.cs`). All in `src/Indice.AspNetCore.Builder/`:
- `var builder = IndiceWebApplicationBuilder.CreateBuilder(args);` creates `WebApplication.CreateBuilder(args).AddMinimalApiDefaults()` (`IndiceWebApplicationBuilder.cs`)
- `var app = builder.Build();` adds the opinionated pipeline (below). `builder.BuildDefault()` gives the plain `WebApplication` without it
- `webAppBuilder.AddMinimalApiDefaults()` also works on a vanilla `WebApplicationBuilder` (`WebApplicationBuilderExtensions.cs`)
- Pieces: `AddApiAuthenticationDefaults()`, `AddApiAuthorizationDefaults()`, `AddProxyDefaults()`, `AddSignalRProxyLegacyAuthentication()`
- Opt-in telemetry and health (`ServiceDefaultsExtensions.cs`, namespace `Microsoft.Extensions.Hosting`): `builder.AddWebServiceDefaults()` (OTel + health checks + `AddStandardResilienceHandler` on all HttpClients), `builder.AddWorkerServiceDefaults()` (OTel + resilience), `builder.AddOpenTelemetryDefaults()`, `builder.AddDefaultHealthChecks()`, `app.MapHealthCheckDefaults()`
**What `AddMinimalApiDefaults()` registers:**
- `AddLocalization(ResourcesPath = "Resources")` and a default CORS policy (any origin, method and header; exposes `Content-Disposition`)
- Auth: JWT Bearer as the default scheme, plus OAuth2 introspection scheme `"Introspection"` for reference tokens (forwarded via `BearerSelector`). Also clears the inbound claim map and adds `AddScopeTransformation()`
- Authorization: one policy, `"BeAdmin"` (JWT scheme, authenticated, `IsAdmin()` or `IsSystemClient()`)
- `ConfigureHttpJsonOptions`: camelCase, ignore nulls, `JsonStringEnumConverter`, plus string-tolerant `Decimal/Double/Int32/Boolean` converters, `JsonAnyStringConverter`, `TypeConverterJsonAdapterFactory`
- `AddProblemDetails` with `instance = "{METHOD} {path}"`, `requestId`, `traceId`
- `AddEndpointParameterFluentValidation(Assembly.GetEntryAssembly())`, `AddGeneralSettings(config)`, `AddProxyForwardedHeaders(config)`
**What `Build()` adds to the pipeline (in order):** certificate forwarding (`General:UseCertificateForwarding`) → forwarded headers + method override (`Proxy:Enabled`) → redirect-to-host rewrite (`General:UseRedirectToHost`) → HTTPS redirection (`General:UseHttpsRedirection`) → HSTS (`General:HstsEnabled`) → `UseCors` → developer exception page (Development + `General:UseDeveloperExceptionPage`) or `UseExceptionHandler` → `UseStatusCodePages` → `UseAuthentication` → `UseAuthorization` → `UseRequestLocalization`. It also prints a startup banner unless running in Production (`General:StartupBannerEnabled` overrides)
**Options (config keys read):** `General:Authority` (and its internal/metadata variants via `GetAuthority(tryInternal: true)`), `General:Api:ResourceName` (JWT audience and introspection client id, default `api1`), `General:Api:Secrets:Introspection`, `Proxy:Enabled|KnownNetworks|KnownProxies|ForwardLimit`, `OTEL_EXPORTER_OTLP_ENDPOINT` (enables the OTLP exporter), Application Insights connection string (`GetApplicationInsightsConnectionString()`, enables Azure Monitor)
**Key types:** `IndiceWebApplicationBuilder` (decorates `WebApplicationBuilder`, implements `IHostApplicationBuilder`), `WebApplicationBuilderExtensions`, `ServiceDefaultsExtensions`, `ServiceDefaultsExtensions.HealthCheckJsonOptions`
**Extension points:** none (a composition library). Customise by calling the individual `Add*Defaults()` on a vanilla builder, or with `BuildDefault()` plus your own pipeline
**Endpoints:** only with `MapHealthCheckDefaults()`: `/health`, `/health/details`, `/alive`. Outside Development they get output caching and a 5 s timeout
**Tests:** none (no test project, and no in-repo consumer: hosts live in templates and consumer repos)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it in a **host** (`Program.cs` of an API, Identity or worker web app) so that every Indice feature's assumptions (camelCase JSON, Problem Details, JWT+introspection, `ResourcesPath = "Resources"`) hold.
- Don't reference it from a feature library (no `src/` feature references it). Feature libraries must not re-configure JSON, auth, CORS or Problem Details.
- OpenTelemetry is **not** wired by `CreateBuilder`/`Build()`. Call `AddWebServiceDefaults()` / `AddOpenTelemetryDefaults()` yourself.

## Usage (from real code)
No in-repo consumer exists. The sketch below is put together from the public signatures in `src/Indice.AspNetCore.Builder/IndiceWebApplicationBuilder.cs` and `ServiceDefaultsExtensions.cs`:
```csharp
var builder = IndiceWebApplicationBuilder.CreateBuilder(args); // = AddMinimalApiDefaults()
builder.AddWebServiceDefaults();                               // opt-in OTel + health + resilience
// builder.Services.AddCaseServer(...) / AddMessaging(...) etc.
var app = builder.Build();                                     // Indice pipeline
app.MapHealthCheckDefaults();
app.Run();
```

## Gotchas
- `AddMinimalApiDefaults()` scans validators only in the **entry assembly**. Feature libraries must register their own (`AddEndpointParameterFluentValidation(typeof(X).Assembly)`).
- Its JSON settings are configured by hand here. They are **not** `JsonSerializerOptionDefaults.GetDefaultSettings()` (`Indice.Common`), and the two lists may drift.
- `UseRouting` is implicit (WebApplication). `Build()` puts `UseCors`/`UseAuthentication`/`UseAuthorization` before any middleware you add after it, so middleware that must run before auth needs `BuildDefault()`.
- Introspection reads `General:Api:Secrets:Introspection` lazily through `GetApiSecret(...)`, which indexes the dictionary directly. If the key is missing, the first reference-token request fails at runtime, not at startup.
- `RequireHttpsMetadata = false`, and the introspection discovery policy has `RequireHttps = false` and `ValidateIssuerName = false`. These are deliberate for internal-authority setups, so don't "fix" them in feature code.
- `MapHealthCheckDefaults()` resolves `HealthCheckJsonOptions` and the `"HealthChecks"` output-cache and timeout policies, so call `AddDefaultHealthChecks()` (or `AddWebServiceDefaults()`) first. `/health/details` is mapped in every environment with no authorization of its own. `Build()` doesn't call `UseOutputCache()` or `UseRequestTimeouts()`, so the host has to add both for the health-check cache and timeout to take effect. The same goes for `WithCacheTag` and the translation-graph cache policy.
- The CLAUDE.md name `AddServiceDefaults()` does not exist. The real methods are `AddWebServiceDefaults()` and `AddWorkerServiceDefaults()`.
