# Indice.Features.Multitenancy.Worker.Azure · v8.64.1 · NuGet: Indice.Features.Multitenancy.Worker.Azure
<!-- generated:start -->
**Depends on:** Indice.Features.Multitenancy.Core, Indice.Services (plus `Microsoft.Azure.Functions.Worker`, isolated worker model)
**Register:**
- `services.AddMultiTenancy<TTenant>()` / `AddMultiTenancy()` → `TenantBuilder<TTenant>` — src/Indice.Features.Multitenancy.Worker.Azure/Configuration/ServiceCollectionExtensions.cs
- `builder.UseFunctionContextAccessor()` then `builder.UseMultiTenancy<TTenant>()` on `IFunctionsWorkerApplicationBuilder` — src/Indice.Features.Multitenancy.Worker.Azure/Configuration/FunctionsWorkerApplicationBuilderExtensions.cs (namespace `Microsoft.Azure.Functions.Worker`)
- `.FromQueueTriggerPayload()` on `TenantBuilder<TTenant>` — src/Indice.Features.Multitenancy.Worker.Azure/TenantBuilderExtensions.cs (**namespace `Indice.Features.Multitenancy.Core`**)
- `services.AddFunctionContextAccessor()` (singleton `IFunctionContextAccessor`; `AddMultiTenancy` already calls it) — src/Indice.Features.Multitenancy.Worker.Azure/IServiceCollectionExtensions.cs
**Options:** none (code-only builder; add a store with Core's `WithStore<T>()` / `WithInMemoryStore(...)`)
**Key types** (namespace `Indice.Features.Multitenancy.Worker.Azure`):
- `TenantAccessorFunctionContext<TTenant>` — the `ITenantAccessor<TTenant>` registered by `AddMultiTenancy`. It reads the tenant cached in `FunctionContext.Items`.
- `IFunctionContextAccessor` / `FunctionContextAccessor` — `AsyncLocal` access to the current `FunctionContext` (the Functions equivalent of `IHttpContextAccessor`)
- `FunctionContextExtensions` (namespace `Microsoft.Azure.Functions.Worker`) — `GetTenant<TTenant>()`, `GetTenant()`, `GetInputData<T>(argumentName)` (reflection over `IFunctionBindingsFeature.InputData`)
**Extension points:** `ITenantStore<TTenant>` / `ITenantResolutionStrategy` from Core. Add custom strategies (e.g. Service Bus payloads) with `TenantBuilder.WithResolutionStrategy<T>()`.
**Endpoints:** none
**Tests:** none
<!-- generated:end -->

## How a tenant reaches a function
1. Producer: `EventDispatcherAzure` / `EventDispatcherAzureServiceBus` (Indice.Services) wrap the payload in `Envelope<T>`. `EnvelopeBase.TenantId` comes from the dispatcher options' `TenantIdSelector`. If no selector is set, it is null. `Envelope<T>.Populate` reads the principal's `tenantId` claim but then overwrites it with the selector value, so set `TenantIdSelector`. See src/Indice.Services/Types/Envelope.cs.
2. Worker: `FunctionContextAccessorMiddleware` stores the `FunctionContext`. `TenantMiddleware<TTenant>` then calls `TenantAccessService<TTenant>.GetTenantAsync()` and caches the result in `FunctionContext.Items`.
3. `FromQueueTriggerPayloadResolutionStrategy` reads the bound argument named **`message`**, decompresses it (`CompressionUtils.Decompress`), deserializes an `EnvelopeBase`, and returns `TenantId`.
4. Inside the function, `EnvelopeBase.GetUserContext()` rebuilds a principal that carries the `tenantId` claim. Messages exposes the selector as `MessageEventDispatcherAzureOptions.TenantIdSelector`.

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| The current tenant inside an isolated Azure Function | `ITenantAccessor<TTenant>` / `context.GetTenant<TTenant>()` | re-parsing the queue message in each function |
| `IHttpContextAccessor`-style access to `FunctionContext` | `IFunctionContextAccessor` | a static/global holder |
| Tenant resolution in Quartz in-process workers (`Indice.Hosting`) | nothing ships for that ? | — |

## Usage (from real code)
No host, worker or test in this repo calls `AddMultiTenancy()` / `UseMultiTenancy()` from this package. Indice.Features.Messages.Worker.Azure references it (csproj) but uses none of its API. Its queue triggers do name the payload parameter `message`, which is what `FromQueueTriggerPayload` reads:
```csharp
[QueueTrigger("%ENVIRONMENT%-" + EventNames.CampaignCreated, Connection = "StorageConnection")] byte[] message,
```
— source: src/Indice.Features.Messages.Worker.Azure/QueueTriggers.cs

## Gotchas
- **Middleware order**: call `UseFunctionContextAccessor()` before `UseMultiTenancy()`, because `FromQueueTriggerPayload` reads the context through `IFunctionContextAccessor`. `FunctionContextAccessorMiddleware` throws `InvalidOperationException` if a context is already set.
- `FromQueueTriggerPayload` makes assumptions you can't change: the parameter is named `message`, the payload is compressed (`UseCompression` on the dispatcher), and the input data casts to `ReadOnlyMemory<byte>`. Check that `byte[]`/`string` trigger parameters actually resolve. ?
- The strategy runs for every function invocation, including non-queue triggers (HTTP, timer). For those, `message` is absent. ?
- `FromQueueTriggerPayloadResolutionStrategy` is `internal`. Use the builder extension, which lives in namespace `Indice.Features.Multitenancy.Core`, not `Microsoft.Extensions.DependencyInjection` like the other packages.
- Do not reference this package together with MultiTenancy.AspNetCore in one project. Both define `AddMultiTenancy<TTenant>(IServiceCollection)` in `Microsoft.Extensions.DependencyInjection`.
- `GetInputData<T>` reaches into the internal `IFunctionBindingsFeature` by reflection, so it can break with `Microsoft.Azure.Functions.Worker` upgrades.
