# Workers integration · v8.64.1 · NuGet: Indice.Features.Workers.Server, Indice.Features.Workers.UI
<!-- generated:start -->
Dashboard + management API over the `Indice.Hosting` worker tables (schema `work`). It is meant for a **separate back-office host**, not the process that calls `AddWorkerHost()`. Full guide: `src/Indice.Features.Workers.UI/README.md`. Product doc: [docs/Workers-Product.md](../../../Workers-Product.md) (placeholder).

## Minimal host setup
No host or test in this repo calls these APIs; the snippet is from the package README (source: `src/Indice.Features.Workers.UI/README.md`, "Install and configure"):
```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(/* audience "workers" */);
builder.Services.AddWorkersEndpoints(options => {
    options.ConfigureDbContext = db => db.UseSqlServer(builder.Configuration.GetConnectionString("WorkerDb"));
});
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseWorkersUI();  // SPA at /workers   (Indice.Features.Workers.UI)
app.MapWorkers();    // API at /api/workers (Indice.Features.Workers.Server)
```
- `AddWorkersEndpoints()` uses `TaskDbContext`. When workers use `UseStoreRelational<TContext>()` with your own context, call `AddWorkerEndpoints<TContext>()` (constraint `DbContext, ITaskDbContext, ILockDbContext`). A `TContext` already registered by the host is reused and `ConfigureDbContext` is ignored. Defined in `src/Indice.Features.Workers.Server/WorkerEndpointsExtensions.cs`.
- Health checks (need an `ITaskDbContext`): `builder.Services.AddHealthChecks().AddWorkerPoisonMessages(...).AddWorkerStuckTasks(...)` in `src/Indice.Features.Workers.Server/WorkerHealthCheckExtensions.cs`.
- Run now requires workers on the relational store (`UseStoreRelational`) with `WorkerHostOptions.RunNowPollingInterval > 0` (default 15 s) (`src/Indice.Hosting/WorkerHostOptions.cs`).

## Options
`WorkerEndpointsOptions` (`src/Indice.Features.Workers.Server/WorkerEndpointsOptions.cs`; code-configured via `Action<>`, no config section):
- `PathPrefix` = `/api/workers` (must equal `WorkerUIOptions.ApiBase`) · `GroupName` = `workers` (OpenAPI group)
- `RequiredScope` = `workers` (`null` skips the scope check) · `StatsCacheDuration` = 10 s (`Zero` disables)
- `MaxPayloadLength` = 1,000,000 chars · `ConfigureDbContext` (default: SQL Server, connection string `WorkerDb`)

`WorkerUIOptions : SpaUIOptions` (`src/Indice.Features.Workers.UI/WorkerUIOptions.cs`, namespace `Indice.Hosting.UI`):
- defaults `ClientId`=`workers-ui`, `Scope`=`openid profile role email workers`, `PathPrefix`=`/workers`, `ApiBase`=`/api/workers`, `DocumentTitle`=`Workers`
- `Lang` (default current UI culture) · `Theme` (default `workers`; sanitized to `[a-z0-9_-]`)
- `Authority` / `Host` / `HeadContent` / `Enabled` inherited from `SpaUIOptions`; `Authority`/`Host` default to config `General:Authority` / `General:Host` (`src/Indice.AspNetCore.EmbeddedUI/SpaUIMiddlewareExtensions.cs`)

`WorkerPoisonMessagesHealthCheckOptions`: `Threshold`, `QueueNames` (empty = all). `WorkerStuckTasksHealthCheckOptions`: `StuckAfter` (1 h), `OverdueAfter` (null = off), `IgnoredTaskIds`. Both named per health-check registration (`src/Indice.Features.Workers.Server/HealthChecks/`).

## Extension points
- `IWorkerDashboardService` (`src/Indice.Features.Workers.Server/Services/IWorkerDashboardService.cs`): registered with `TryAddScoped`, so a host can register its own implementation **before** `AddWorkersEndpoints()`.
- Custom worker-table context: implement `ITaskDbContext` + `ILockDbContext` on your `DbContext`, call `builder.ApplyWorkerConfiguration(Database.ProviderName)` in `OnModelCreating`, then `AddWorkerEndpoints<TContext>()`.
- SPA theming: `WorkerUIOptions.Theme` + `HeadContent` (custom daisyUI theme).
- No events, workflows or handler interfaces to implement.

## Events
None published, none consumed. Changes are plain DB writes observed by workers (`Enabled` flag, `$run-now:{taskId}` queue messages, deleted locks).

## Authorization
All routes require the group policy `WorkerPolicies.BeWorkersReader`; every write route adds `WorkerPolicies.BeWorkersAdmin` (`src/Indice.Features.Workers.Server/WorkerPolicies.cs`, registered in `WorkerEndpointsExtensions.cs`). Both require an authenticated user **and** the `RequiredScope` (`workers`) **and** a role:
| Policy | Who (`Security/WorkersClaimsPrincipalExtensions.cs`) | Guards |
|---|---|---|
| `BeWorkersReader` | `CanReadWorkers()`: `IsAdmin()`, `BasicRoleNames.WorkersAdmin` or `BasicRoleNames.WorkersReader` | every `GET` |
| `BeWorkersAdmin` | `CanManageWorkers()`: `IsAdmin()` or `BasicRoleNames.WorkersAdmin` | enqueue, edit, requeue, delete, enable/disable, run now, release lock |
Roles are checked as `IsInRole` or `HasRoleClaim`. Role constants live in `src/Indice.Common/Security/BasicRoleNames.cs`. A machine client with only the scope gets `403`. `GET me` returns `WorkerDashboardPermissions.CanManage` so the SPA hides write actions.

Endpoints (`src/Indice.Features.Workers.Server/Endpoints/WorkerDashboardApi.cs`, tag `Workers`): `me`, `stats`, `queues`, `queues/{queueName}`, `queues/{queueName}/messages` (GET/POST), `messages/{messageId}` (GET/PUT), `messages/requeue`, `messages/delete`, `scheduled-tasks`, `scheduled-tasks/{taskId}`, `scheduled-tasks/{taskId}/enabled` (PUT), `scheduled-tasks/{taskId}/run` (POST → 202), `locks`, `locks/{lockId}` (DELETE), `servers`.

## Embedding the UI
`app.UseWorkersUI(o => ...)` (`src/Indice.Features.Workers.UI/WorkerDashboardUIMiddlewareExtensions.cs`) serves the embedded SPA via `SpaUIMiddleware`; `index.html` tokens `%(Lang)`, `%(Theme)` plus the base `SpaUIOptions` tokens. Identity server prerequisites: API scope `workers`; SPA client `workers-ui` (code + PKCE, no secret, redirect URIs `{host}/workers/auth-callback`, `{host}/workers/auth-renew`, post-logout `{host}/workers/logged-out`); roles `WorkersReader` / `WorkersAdmin` emitted to the API. Changing `PathPrefix` needs matching client redirect URIs and `ApiBase`.

## Dependencies on other products
None. Depends only on horizontal libraries: `Indice.Hosting` (tables, conventions), `Indice.AspNetCore` (parameter validation, OpenAPI helpers), `Indice.AspNetCore.EmbeddedUI`, `Indice.Common` (`BasicRoleNames`, `IsAdmin()`). The identity server is any OIDC provider; the scope/client/role names are string contracts, not code references.
<!-- generated:end -->
## Breaking-change notes   <!-- review -->
- Registration method names are inconsistent: `AddWorkersEndpoints()` (non-generic) vs `AddWorkerEndpoints<TContext>()`. XML docs on `MapWorkers()` still mention `AddWorkerDashboard()` / `WorkerDashboardOptions`, which do not exist.
- `Indice.Hosting` changed the `QMessage` index to `(QueueName, Date)` incl. `State`, `DequeueCount`; hosts must add a migration (README "Database index").
