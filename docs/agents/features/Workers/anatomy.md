# Workers anatomy · v8.64.1
<!-- generated:start -->
Workers is a **dashboard and management API over `Indice.Hosting`** (Quartz scheduled tasks, relational message queues, distributed locks). There is **no `Workers.Core`**: no own `DbContext`, entities or migrations. It reads and writes the `work` schema tables that `Indice.Hosting` owns. Product doc: [docs/Workers-Product.md](../../../Workers-Product.md) (currently a placeholder); the real guide is `src/Indice.Features.Workers.UI/README.md`.

## Projects
- **Workers.Server** (`src/Indice.Features.Workers.Server`, NuGet `Indice.Features.Workers.Server`): minimal API (`AddWorkersEndpoints()` / `AddWorkerEndpoints<TContext>()` + `MapWorkers()`), `IWorkerDashboardService`, two health checks, policies. Refs `Indice.AspNetCore`, `Indice.Hosting`.
- **Workers.UI** (`src/Indice.Features.Workers.UI`, NuGet `Indice.Features.Workers.UI`): embeds the built SPA, `app.UseWorkersUI()` + `WorkerUIOptions` (namespace `Indice.Hosting.UI`). Refs `Indice.AspNetCore.EmbeddedUI`; Debug builds also build the `.esproj`.
- **Workers.App** (`src/Indice.Features.Workers.App`, `.esproj`, `IsPackable=false`): Angular 20 standalone, zoneless, signals; Tailwind 4 + daisyUI 5; OIDC via `@indice/ng-auth`; Karma/Jasmine specs. Built to `dist/workers-app/browser`.
- No `Core`, no worker project, no .NET test project.

## Domain model
The entities are **not in this product**. They live in `Indice.Hosting` (tables in schema `work`, mapped by `ApplyWorkerConfiguration`):
- `DbQMessage` (`src/Indice.Hosting/Data/Models/DbQMessage.cs`, table `work.QMessage`): a queue message. `QueueName`, `Payload` (JSON), `Date` (visible-from, UTC), `DequeueCount`, `State` (`QMessageState`: `Poison`=-1, `New`=0, `Dequeued`=1, in `src/Indice.Hosting/Models/Enums.cs`), `RowVersion`. Dashboard: read, enqueue, edit, requeue, delete.
- `DbScheduledTask` (`src/Indice.Hosting/Data/Models/DbScheduledTask.cs`, table `work.ScheduledTask`): one row per Quartz job key (`{group}.{name}`), created on its first run. `Status` (`ScheduledTaskStatus`: `Idle`, `Running`), `Enabled` (`bool?`, null = enabled), `WorkerId`, `LastExecution`, `NextExecution`, `Errors`, `LastErrorDate`, `Progress`, `Payload` (state). Dashboard: read, toggle `Enabled`.
- `DbLock` (`src/Indice.Hosting/Data/Models/DbLock.cs`, table `work.Lock`): distributed lock lease (`Name`, `ExpirationDate`, `Duration`). Dashboard: read, force-delete.
- Contexts: `ITaskDbContext` / `ILockDbContext` (`src/Indice.Hosting/Data/ITaskDbContext.cs`), default implementation `TaskDbContext` (`src/Indice.Hosting/Data/TaskDbContext.cs`). Mappings: `src/Indice.Hosting/Data/Mappings/`.
- Conventions: `HostingConventions.PoisonSuffix` (`-poison`), `RunNowQueuePrefix` (`$run-now:`), `GetRunNowQueueName()` in `src/Indice.Hosting/Constants.cs`.

Dashboard-only view models (`src/Indice.Features.Workers.Server/Models/`): `QueueMessageStatus` (`Enqueued`, `Scheduled`, `Retrying`, `Poison`, `Dequeued`) is **derived**, never stored: see `QueueMessageStatusRules`. `ScheduledTaskState` (`Idle`, `Running`) mirrors `ScheduledTaskStatus`. Others: `DashboardStats`, `QueueInfo`, `QueueMessageListItem`/`QueueMessageDetails`, `ScheduledTaskInfo`/`ScheduledTaskDetails`, `LockInfo`, `WorkerServerInfo`, `WorkerDashboardPermissions`.

## Main flows
1. **Counters**: `GET stats` → `WorkerDashboardHandlers.GetStats` (IMemoryCache, `StatsCacheDuration`) → `WorkerDashboardService.GetStats` (queue reads in `READ UNCOMMITTED`). Every write endpoint calls `InvalidateStats`. Files: `Endpoints/WorkerDashboardHandlers.cs`, `Services/WorkerDashboardService.cs`.
2. **Browse a queue**: `GET queues/{queueName}/messages?status=` → `GetQueueMessages` → `QueueMessageStatusRules.WhereStatus` over `DbQMessage`. Logical queue = physical name minus `-poison`; `$run-now:` queues are hidden.
3. **Requeue / edit / delete**: `POST messages/requeue`, `PUT messages/{id}` → `ExecuteUpdateAsync` strips `-poison`, sets `State=New`, `DequeueCount=0`, `Date=now`. `POST messages/delete` → `ExecuteDeleteAsync`. Admin policy.
4. **Enqueue**: `POST queues/{queueName}/messages` → handler `ValidateQueueName` (≤400 chars, not `$run-now:`, not `-poison`) → `EnqueueMessage` inserts `DbQMessage` (`State=New`, `Date`=max(now, `VisibleAt`)).
5. **Run now**: `POST scheduled-tasks/{taskId}/run` → `RunScheduledTask` (serializable transaction; returns an existing pending request) inserts a message in `$run-now:{taskId}` → picked up by `RunNowJob` (`src/Indice.Hosting/Tasks/RunNowJob.cs`) in the worker process every `WorkerHostOptions.RunNowPollingInterval` → `ScheduledJob` runs even when disabled. Returns `202 Accepted`.
6. **Enable / disable**: `PUT scheduled-tasks/{taskId}/enabled` → `ExecuteUpdateAsync` on `DbScheduledTask.Enabled`; `ScheduledJob` (`src/Indice.Hosting/Tasks/ScheduledJob.cs`) skips runs when `Enabled == false`. Release lock: `DELETE locks/{lockId}` → `ExecuteDeleteAsync` on `DbLock`.

## Where changes go
| To add… | Put it in | Follow this exemplar |
|---|---|---|
| an API endpoint | `Endpoints/WorkerDashboardApi.cs` (route) + `WorkerDashboardHandlers.cs` (thin handler) + `IWorkerDashboardService` | `src/Indice.Features.Workers.Server/Endpoints/WorkerDashboardApi.cs` (`scheduled-tasks/{taskId}/enabled`) |
| a request validator | `Endpoints/WorkerDashboardValidators.cs` + `.WithParameterValidation<T>()` on the route | `src/Indice.Features.Workers.Server/Endpoints/WorkerDashboardValidators.cs` |
| an entity + EF configuration + migration | **`Indice.Hosting`**, not here: `Data/Models/` + `Data/Mappings/`. Hosting ships no migrations; hosts add them to their own context | `src/Indice.Hosting/Data/Mappings/DbScheduledTaskMap.cs` |
| a service / business rule | `Services/WorkerDashboardService.cs`; status classification only in `QueueMessageStatusRules` | `src/Indice.Features.Workers.Server/Services/QueueMessageStatusRules.cs` |
| a health check | `HealthChecks/` + an `Add*` in `WorkerHealthCheckExtensions.cs` | `src/Indice.Features.Workers.Server/HealthChecks/WorkerStuckTasksHealthCheck.cs` |
| an authorization rule | `WorkerPolicies.cs` + `Security/WorkersClaimsPrincipalExtensions.cs` | `src/Indice.Features.Workers.Server/WorkerEndpointsExtensions.cs` |
| an event or event handler | none: Workers publishes and handles no events | n/a |
| an Angular page | `src/Indice.Features.Workers.App/src/app/features/<area>/` + `app.routes.ts` | `src/Indice.Features.Workers.App/src/app/features/scheduled/` |
| an Angular API call | `core/services/workers-api.service.ts` (`WORKERS_API_BASE_URL`) | `src/Indice.Features.Workers.App/src/app/core/services/workers-api.service.ts` |
| an SPA config token | `WorkerUIOptions.ConfigureIndexParameters` + `browser/index.html` + `core/models/settings.ts` | `src/Indice.Features.Workers.UI/WorkerUIOptions.cs` (`Theme`) |

## Tests
- **No .NET test project** for Workers (`test/` has no `Indice.Features.Workers*`). The underlying store is covered in `test/Indice.Hosting.Tests` (`MessageQueueIntegrationTests.cs`, `ScheduledTaskStoreInMemoryServiceTests.cs`, `OutboxIntegrationTests.cs`). New server tests: create `test/Indice.Features.Workers.Tests` (xUnit + Moq; local SQL for `ExecuteUpdate`/`READ UNCOMMITTED` paths) ?
- Angular specs (Karma/Jasmine, `npx ng test --watch=false --browsers=ChromeHeadless`): exemplar `src/Indice.Features.Workers.App/src/app/features/queues/queue-detail-page.component.spec.ts`; also `features/scheduled/cron.spec.ts`, `shared/payload-dialog.component.spec.ts`.
<!-- generated:end -->
## Product-specific conventions   <!-- review -->
- Runs in its **own host**, not the worker process; it registers its own `ITaskDbContext`/`ILockDbContext` (`TryAddScoped`) and reuses a host-registered `TContext` if present.
- `IWorkerDashboardService` is registered **scoped** (`TryAddScoped`), not transient as the platform default.
- Validators live in `Endpoints/`, not `Services/Validators/`.
- List endpoints `queues`, `scheduled-tasks`, `locks`, `servers` return `List<T>`, not `ResultSet<T>`; only queue messages are paged.
- Queue reads use `READ UNCOMMITTED` so they never block dequeuing workers; counters may be slightly off.
- Status of a message is computed, so `Classify` (in memory) and `WhereStatus` (SQL) must stay in sync.
- No events, no `IPlatformEventService`; all changes are plain DB writes that workers observe.
