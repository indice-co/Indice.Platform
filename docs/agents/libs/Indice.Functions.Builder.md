# Indice.Functions.Builder · v8.64.1 · NuGet: Indice.Functions.Builder
<!-- generated:start -->
**Depends on:** no platform project refs (`Microsoft.Azure.Functions.Worker` 2.x + Http.AspNetCore, OpenTelemetry, `Azure.Monitor.OpenTelemetry.AspNetCore`, `Microsoft.Extensions.Diagnostics.HealthChecks`)
**Register:**
- `var builder = IndiceFunctionsApplicationBuilder.CreateBuilder(args); ... builder.Build().Run();`: wraps `FunctionsApplication.CreateBuilder` and applies the defaults (`src/Indice.Functions.Builder/IndiceFunctionsApplicationBuilder.cs`, namespace `Microsoft.Extensions.Hosting`)
- Or, on a vanilla builder, `builder.ConfigureFunctionsDefaults()` (`ServiceDefaultsExtensions.cs`), which equals the two calls below
- `services.AddWorkerServiceOpenTelemetry(environment)`: tracing (ASP.NET Core + HttpClient). OTLP exporter if `OTEL_EXPORTER_OTLP_ENDPOINT` is set; Azure Monitor if `APPLICATIONINSIGHTS_CONNECTION_STRING` is set (`OpenTelementryServiceExtentions.cs`, namespace `Indice.Functions.Builder`)
- `services.AddFunctionHealthChecks()` → `IHealthChecksBuilder` with a `"self"` check tagged `live` (`HealthCheckServiceFunctionExtension.cs`)
**Options:** none. Environment variables only: `OTEL_EXPORTER_OTLP_ENDPOINT`, `APPLICATIONINSIGHTS_CONNECTION_STRING`, `OTEL_SERVICE_NAME` / `OTEL_RESOURCE_ATTRIBUTES` (resource detector)
**Key types:**
- `IndiceFunctionsApplicationBuilder`: `IHostApplicationBuilder` + `IFunctionsWorkerApplicationBuilder` decorator (`Services`, `Configuration`, `Use(middleware)`, `Build()`)
- `HealthCheckFunctions`: anonymous HTTP-trigger functions `HealthCheck`, `HealthCheckDetails`, `Alive`
- `ServiceDefaultsExtensions.ConfigureFunctionsDefaults(FunctionsApplicationBuilder)`
- `HealthCheckServiceFunctionExtension.AddFunctionHealthChecks`; internal `DefaultHealthCheckService` (a port of ASP.NET Core's)
**Extension points:** add your own checks to the `IHealthChecksBuilder` returned by `AddFunctionHealthChecks()`; add worker middleware with `builder.Use(...)`
**Endpoints:** GET/POST `health` (status name), `health/details` (full `HealthReport`), `alive` (checks tagged `live` only), all `AuthorizationLevel.Anonymous`, under the Functions route prefix (default `api/`)
**Tests:** none
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it as the `Program.cs` entry point of an isolated-worker Azure Functions app that should get Indice telemetry and health-check defaults. It's the Functions counterpart of `IndiceWebApplicationBuilder` (Indice.AspNetCore.Builder).
- Don't use it in ASP.NET Core hosts. Use Indice.AspNetCore.Builder (`AddOpenTelemetryDefaults()`, `AddDefaultHealthChecks()`) there.
- It doesn't wire queues or job handlers. The Functions-based workers (`Indice.Features.Messages.Worker.Azure`, `Indice.Features.Multitenancy.Worker.Azure`) don't reference this package.
- No in-repo consumer exists. It's meant for client or template Function apps (?).

## Usage (from real code)
No consumer in `src/` or `test/`. The entry point, as defined in src/Indice.Functions.Builder/IndiceFunctionsApplicationBuilder.cs:
```csharp
public static IndiceFunctionsApplicationBuilder CreateBuilder(string[] args) {
    var builder = FunctionsApplication.CreateBuilder(args);
    builder.ConfigureFunctionsDefaults();
    return new IndiceFunctionsApplicationBuilder(builder);
}
```

## Gotchas
- Unlike `IndiceWebApplicationBuilder`, `Build()` adds nothing: no JSON, Problem Details, auth or FluentValidation defaults. Only OTel tracing and health checks, applied in `CreateBuilder`.
- Metrics are not exported. `AddMetrics` is commented out, and the Functions host exports only logs and traces.
- `health/details` returns the full `HealthReport` anonymously. Consider what your custom checks put in `Data` and `Description`.
- Every `AddFunctionHealthChecks()` call registers another `"self"` check. Calling it again after `CreateBuilder` (which already calls it) duplicates `"self"`, and `DefaultHealthCheckService` throws on duplicate names when it is constructed. Add checks with `builder.Services.AddHealthChecks()`-style registration instead (?).
- Whether the Functions SDK discovers `HealthCheckFunctions` from this referenced assembly depends on the worker's function-metadata generation (?).
- It's versioned in the `VersionPrefixAspNet` family, not `VersionPrefixCore`.
- File and class names are misspelled (`OpenTelementryServiceExtentions`). Grep for the misspelling.
