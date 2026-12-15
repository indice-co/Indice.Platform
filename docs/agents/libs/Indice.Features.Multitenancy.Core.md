# Indice.Features.Multitenancy.Core · v8.64.1 · NuGet: Indice.Features.Multitenancy.Core
<!-- generated:start -->
**Depends on:** none (only `Microsoft.Extensions.DependencyInjection.Abstractions`)
**Register:** `services.AddMultiTenancyCore<TTenant>()` / `AddMultiTenancyCore()` → returns `TenantBuilder<TTenant>`. Defined in src/Indice.Features.Multitenancy.Core/Configuration/ServiceCollectionExtensions.cs (namespace `Microsoft.Extensions.DependencyInjection`). Hosts normally call the transport-specific `AddMultiTenancy()` from MultiTenancy.AspNetCore or Multitenancy.Worker.Azure, which wraps this one.
**Options:** none. Configure through the fluent `TenantBuilder<TTenant>`:
- `WithResolutionStrategy<TStrategy>(lifetime)` / `WithResolutionStrategy(factory, lifetime)` — adds one more `ITenantResolutionStrategy`
- `WithStore<TStore>(lifetime)` / `WithStore(factory, lifetime)` — registers the `ITenantStore<TTenant>`
- `WithInMemoryStore(tenants, lifetime)` — `TenantStoreInMemory<TTenant>` (src/Indice.Features.Multitenancy.Core/Configuration/TenantBuilderExtensions.cs)
**Key types** (namespace `Indice.Features.Multitenancy.Core`):
- `Tenant` — `Id` (Guid), `Identifier` (host/name/alias), `ConnectionString?`, `Items` dictionary. Subclass it for custom tenant data.
- `ITenantAccessor<TTenant>.Tenant` — the tenant already resolved for the current operation (implementations live in the AspNetCore / Worker.Azure packages)
- `TenantAccessService<TTenant>.GetTenantAsync()` — runs the strategies, then loads from the store; `DefaultTenantAccessService` for plain `Tenant`
- `TenantStoreExtensions.CheckAccessAsync(tenantId, userId, level)` — `GetAccessLevelAsync(...) >= level`
- `TenantStoreInMemory<TTenant>` (namespace `...Core.Stores`) — test store, every user gets access level `2`
**Extension points:**
- `ITenantStore<TTenant>` — **you must implement this for production**: `GetTenantAsync(identifier)`, `GetAccessLevelAsync(tenantId, userId)` (int, null = not a member), `LogActivityAsync(tenantId, userId)`
- `ITenantResolutionStrategy.GetTenantIdentifierAsync()` — maps the current operation to a tenant identifier (built-ins: Host/Route/Header in AspNetCore, queue payload in Worker.Azure)
**Endpoints:** none
**Tests:** none (no test project references any Multitenancy package)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| The tenant contract shared by HTTP hosts and Azure Functions | this package (`Tenant`, `ITenantStore<T>`, `ITenantResolutionStrategy`) | a product-local tenant model |
| Tenant resolution in an ASP.NET Core host | Indice.Features.MultiTenancy.AspNetCore `AddMultiTenancy()` | calling `AddMultiTenancyCore()` directly |
| Tenant resolution in an isolated Azure Functions worker | Indice.Features.Multitenancy.Worker.Azure | — |
| Legacy route-based tenant claims | not `Indice.AspNetCore`'s `[Obsolete]` `UseTenantFromRoute<TDbContext,TTenant>` / `ITenant` | — |

## Usage (from real code)
No host or test in this repo calls it directly. The only callers are the two transport packages:
```csharp
public static TenantBuilder<TTenant> AddMultiTenancy<TTenant>(this IServiceCollection services) where TTenant : Tenant {
    var builder = services.AddMultiTenancyCore<TTenant>();
    services.AddHttpContextAccessor();
    services.AddDistributedMemoryCache();
    services.AddTransient<ITenantAccessor<TTenant>, TenantAccessorHttpContext<TTenant>>();
    services.AddTransient<IAuthorizationHandler, BeTenantMemberHandler<TTenant>>();
    return builder;
}
```
— source: src/Indice.Features.MultiTenancy.AspNetCore/Configuration/ServiceCollectionExtensions.cs

## Gotchas
- **Naming**: this project and its namespace use `Multitenancy` (lower-case t). Methods are `AddMultiTenancy*` / `UseMultiTenancy` (upper-case T). The AspNetCore sibling folder/assembly is `MultiTenancy`.
- **No store ships**, except the in-memory one for tests. Without `WithStore`/`WithInMemoryStore`, `TenantAccessService` fails to resolve `ITenantStore<TTenant>`.
- Strategies run in registration order and the first non-null identifier wins. If none match, `GetTenantAsync(null!)` is still called on the store, so your store must handle a null identifier.
- Access levels are plain `int`s with no defined meaning in code. ? (see questions)
- `AddMultiTenancyCore` uses `Add*`, not `TryAdd*`, and `WithResolutionStrategy` appends. Calling it twice registers duplicates.
- Core, AspNetCore and Worker.Azure each declare `Microsoft.Extensions.DependencyInjection.ServiceCollectionExtensions` / `TenantBuilderExtensions`. Use the extension-method syntax; referring to these static classes by name is ambiguous.
- `ITenantStore` XML docs say to keep per-tenant secrets (connection strings) in a secure store such as Key Vault, not in `Tenant.ConnectionString` literals.
