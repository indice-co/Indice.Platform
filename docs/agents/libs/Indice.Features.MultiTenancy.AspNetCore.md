# Indice.Features.MultiTenancy.AspNetCore · v8.64.1 · NuGet: Indice.Features.MultiTenancy.AspNetCore
<!-- generated:start -->
**Depends on:** Indice.Features.Multitenancy.Core (plus the `Microsoft.AspNetCore.App` framework reference)
**Register:**
- `services.AddMultiTenancy<TTenant>()` / `AddMultiTenancy()` → `TenantBuilder<TTenant>` — src/Indice.Features.MultiTenancy.AspNetCore/Configuration/ServiceCollectionExtensions.cs
- `app.UseMultiTenancy<TTenant>()` / `UseMultiTenancy()` — src/Indice.Features.MultiTenancy.AspNetCore/Configuration/ApplicationBuilderExtensions.cs (class `IApplicationBuilderExtensions`)
- Builder strategies `.FromHost()`, `.FromRoute(routeParameterName = "tenantId")`, `.FromHeader(headerName = "X-Tenant-Id")` — src/Indice.Features.MultiTenancy.AspNetCore/Configuration/TenantBuilderExtensions.cs
- Authorization: `options.AddTenantMemberPolicy(policyName, accessLevel)`, `policyBuilder.RequireTenantMembership(accessLevel)` — src/Indice.Features.MultiTenancy.AspNetCore/Configuration/AuthorizationOptionsExtensions.cs
**Options:** none (code-only builder; see Indice.Features.Multitenancy.Core for `WithStore` / `WithInMemoryStore`)
**Key types** (namespace `Indice.Features.Multitenancy.AspNetCore`, lower-case t):
- `TenantAccessorHttpContext<TTenant>` — the `ITenantAccessor<TTenant>` registered by `AddMultiTenancy`. It reads the tenant cached in `HttpContext.Items`.
- `HttpContextExtensions.GetTenant<TTenant>()` / `GetTenant()` on `HttpContext` (namespace `Microsoft.AspNetCore.Http`)
- `Strategies.HostResolutionStrategy` (`Request.Host.Host`), `Strategies.RouteResolutionStrategy`, `Strategies.HeaderResolutionStrategy`
- `Authorization.BeTenantMemberRequirement` (`Level`, `EnableApplicationMembership`, const `PolicyName = "BeTenantMember"`)
- `Authorization.BeTenantMemberHandler<TTenant>` — succeeds for system clients (`system` / `client_system` claim = true) or when `ITenantStore.CheckAccessAsync` passes for `sub`. With `EnableApplicationMembership` it falls back to `client_id`.
**Extension points:** `ITenantStore<TTenant>` and `ITenantResolutionStrategy` from Core. Add custom strategies with `TenantBuilder.WithResolutionStrategy<T>()`.
**Endpoints:** none
**Tests:** none
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| Resolve the tenant of an HTTP request (host, route value or header) | `AddMultiTenancy().FromRoute()/FromHeader()/FromHost().WithStore<T>()` + `app.UseMultiTenancy()` | `Indice.AspNetCore`'s `[Obsolete]` `UseTenantFromRoute<TDbContext,TTenant>` |
| Read the current tenant in a service | inject `ITenantAccessor<TTenant>` | `IHttpContextAccessor` + `Items["TENANT_KEY"]` |
| Gate an endpoint on tenant membership + access level | `RequireTenantMembership(level)` / `AddTenantMemberPolicy(name, level)` | custom role checks |
| Pass the tenant id to an embedded SPA | `SpaUIOptions.TenantIdAccessor` (Indice.AspNetCore.EmbeddedUI) | — |

## Usage (from real code)
```csharp
public static void AddMultitenantCampaignsManagementPolicy(this AuthorizationOptions options, int accessLevel, string requiredScope = MessagesApi.Scope) =>
    options.AddPolicy(BeCampaignManagerRequirement.PolicyName, policyBuilder => policyBuilder
        .AddAuthenticationSchemes(MessagesApi.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .RequireAssertion(x => x.User.HasScope(requiredScope))
        .RequireTenantMembership(accessLevel));
```
— source: src/Indice.Features.Messages.AspNetCore/Authorization/MessagingAuthorizationExtensions.cs (called by `MessageEndpointOptions.UseMultiTenancy(accessLevel)` in src/Indice.Features.Messages.AspNetCore/MessageFeatureExtensions.cs). No host or test in the repo calls `AddMultiTenancy()` / `app.UseMultiTenancy()`.

## Gotchas
- **Naming**: folder, csproj and assembly are `Indice.Features.MultiTenancy.AspNetCore` (upper-case T). The namespace, `slnx`/`slnf` entries and Messages' `PackageReference` all spell it `Multitenancy`. This works on Windows and on NuGet, which are case-insensitive. Case-sensitive file systems may fail on the solution paths. ?
- **Product helpers don't register the core**: Messages' `UseMultiTenancy(accessLevel)` only adds the policy. The host must also call `services.AddMultiTenancy().With...Store()` + a strategy, plus `app.UseMultiTenancy()`. Otherwise `BeTenantMemberHandler` is never registered, or no tenant is ever resolved.
- **Middleware order**: `FromRoute` (and, per its XML remarks, `FromHeader`) needs `UseRouting()` before `UseMultiTenancy()`. The handler runs during authorization, so `UseMultiTenancy()` must come before `UseAuthorization()`. ?
- If no tenant is resolved, the handler does nothing (neither succeeds nor fails), so the policy denies. Anonymous users are skipped the same way.
- Membership results are cached in `IDistributedCache` for 5 minutes (sliding), with key `m-{memberId}-t-{tenantId}-l-{level}`. `AddMultiTenancy` adds `AddDistributedMemoryCache()`. Access changes in the store take up to 5 minutes to apply.
- `LogActivityAsync` runs only on a cache miss that grants access, not on every request.
- `BeTenantMemberRequirement.PolicyName` (`"BeTenantMember"`) is not registered automatically. `RequireTenantMembership` cannot set `EnableApplicationMembership`; construct the requirement yourself for that.
- `IsSystemClient` is reimplemented internally here instead of using `Indice.Security.ClaimsPrincipalExtensions.IsSystemClient`, because this package doesn't reference Indice.Common.
- Don't reference this package together with Multitenancy.Worker.Azure in one project. Both define `AddMultiTenancy<TTenant>(IServiceCollection)` in the same namespace, so the call is ambiguous.
