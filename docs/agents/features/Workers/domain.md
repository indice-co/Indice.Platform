# Workers domain · v8.64.1
Product doc: docs/Workers-Product.md (currently a placeholder; see `src/Indice.Features.Workers.UI/README.md`)

The stored domain belongs to `Indice.Hosting`; Workers only derives views over it and performs operator actions.

## Glossary   <!-- draft -->
- **Queue (physical)**: value of `DbQMessage.QueueName`. **Logical queue**: physical name minus `-poison` (`QueueMessageStatusRules.GetLogicalQueueName`); `orders` and `orders-poison` are one row.
- **Poison queue / poison message**: a message that failed more than its queue's retry limit; stored under `{queue}-poison` or with `State = Poison` (`HostingConventions.PoisonSuffix`).
- **Enqueued / Scheduled / Retrying / Poison / Dequeued**: derived `QueueMessageStatus` of a message (see lifecycle below).
- **Attempts**: `DbQMessage.DequeueCount`, the number of failed attempts.
- **Visible at / Date**: `DbQMessage.Date`, UTC time from which a worker may dequeue the message.
- **Requeue**: make messages visible now with attempts reset; poison messages move back to their logical queue.
- **Scheduled task**: a Quartz job hosted by a worker; its row (`DbScheduledTask`, id = Quartz job key `{group}.{name}`) appears only after its first run.
- **Enabled**: `DbScheduledTask.Enabled`; `false` makes the worker skip scheduled runs, `null` counts as enabled.
- **Run now / run request**: a message in the internal queue `$run-now:{taskId}` asking a worker to run the task once outside its schedule.
- **Failing task**: `LastRunFailed`: `LastErrorDate >= LastExecution`, or (legacy rows without `LastErrorDate`) any stored `Errors`.
- **Server / worker**: a distinct `DbScheduledTask.WorkerId`; derived only from scheduled-task rows, so queue-only workers never appear.
- **Lock**: `DbLock`, a distributed lease (`Name`, `ExpirationDate`, `Duration`); **expired** when `ExpirationDate < now`; **release** = delete the row.
- **Stuck task** (health check): `Running` with `LastExecution` older than `StuckAfter`. **Overdue task**: enabled, not running, `NextExecution` older than `OverdueAfter`.
- **Officer** ?: the operator persona named in code comments and `TODO.md`; not a role in code.

## Status lifecycles   <!-- draft -->
**`QueueMessageStatus`** (derived, not stored). First match wins: Poison → Dequeued → Scheduled → Retrying → Enqueued (`src/Indice.Features.Workers.Server/Services/QueueMessageStatusRules.cs`):
- Poison: name ends with `-poison` or `State == Poison`. Set by `Indice.Hosting` on final failure: the relational store re-enqueues under the `-poison` name (`src/Indice.Hosting/Services/MessageQueueRelational.cs` + `DefaultQueueNameResolver.cs`); the obsolete EF store sets `State = Poison` (`src/Indice.Hosting/Services/MessageQueueEF.cs`).
- Dequeued: `State == Dequeued`. Only the obsolete EF queue store leaves such rows (`MessageQueueEF`); the relational store deletes processed messages.
- Scheduled: `Date > now`. Retrying: `Date <= now` and `DequeueCount > 0`. Enqueued: `Date <= now` and `DequeueCount == 0`.
- Dashboard transitions (all `BeWorkersAdmin`, `src/Indice.Features.Workers.Server/Services/WorkerDashboardService.cs`):
  - any status → Enqueued: `RequeueMessages` / `UpdateMessage` (strip `-poison`, `State=New`, `DequeueCount=0`, `Date=now`).
  - (new) → Enqueued or Scheduled: `EnqueueMessage` (`Date` = later of now and `VisibleAt`).
  - any → gone: `DeleteMessages`. Worker processing also removes the row (relational store).

**`ScheduledTaskStatus`** `Idle` ↔ `Running` (`src/Indice.Hosting/Models/Enums.cs`): set only by the worker in `src/Indice.Hosting/Tasks/ScheduledJob.cs` (Running at start, Idle at end). The dashboard never writes it; a worker that dies mid-run leaves the row `Running` (shown as is; flagged by `WorkerStuckTasksHealthCheck`).

**`Enabled`** `true/null` ↔ `false`: set only by the dashboard (`SetScheduledTaskEnabled`); read by `ScheduledJob`, which skips runs when `false` unless the run is a run-now.

**Run request**: pending (message in `$run-now:{taskId}`) → claimed by `RunNowJob` (`src/Indice.Hosting/Tasks/RunNowJob.cs`, marks `Dequeued`) → task runs; discarded after `WorkerHostOptions.RunNowExpiration` (10 min default).

## Business rules and invariants   <!-- review -->
- Reading requires the `workers` scope (unless `RequiredScope = null`) and `WorkersReader`, `WorkersAdmin` or admin; every change requires `WorkersAdmin` or admin. Scope alone is never enough. — `src/Indice.Features.Workers.Server/WorkerEndpointsExtensions.cs`, `Security/WorkersClaimsPrincipalExtensions.cs`
- A message cannot be enqueued into a poison queue or a `$run-now:` queue, and queue names are ≤ 400 chars. — `ValidateQueueName` in `src/Indice.Features.Workers.Server/Endpoints/WorkerDashboardHandlers.cs`
- Enqueued/edited payloads must be non-empty valid JSON ≤ `MaxPayloadLength` (1,000,000). The payload is **not** checked against the queue's work-item type. — `src/Indice.Features.Workers.Server/Endpoints/WorkerDashboardValidators.cs`
- Bulk requeue/delete: 1 to 1000 ids. — `MessageIdsRequestValidator`
- At most one pending run request per task; concurrent requests return the same one (serializable transaction). Run now works on disabled tasks and does not re-enable them. Tasks that never ran return 404. — `WorkerDashboardService.RunScheduledTask`
- Enable/disable never conflicts with a running worker: the worker never overwrites `Enabled` (comment in `WorkerDashboardService.SetScheduledTaskEnabled`).
- Editing a message that a worker already dequeued returns 404 (row is gone), so a message in progress is never overwritten. — `WorkerDashboardService.UpdateMessage`
- `$run-now:` queues are hidden from queue lists and counters. — `WorkerDashboardService` (`RunNowQueuePrefix` filter)
- Stats are cached per `PathPrefix` for `StatsCacheDuration` and invalidated by every write endpoint. — `WorkerDashboardHandlers.GetStats` / `InvalidateStats`
- All API dates are UTC; a `VisibleAt` without offset is treated as UTC. — `WorkerDashboardService.EnqueueMessage`

## Open questions
- Should requeue be allowed for non-poison messages (Retrying/Scheduled), or only Poison → queue? Code allows all; a `todo` asks. — `src/Indice.Features.Workers.Server/Services/IWorkerDashboardService.cs`
- Is 1000 the intended bulk limit, and should "requeue all poison of a queue" exist? — `todo` in `src/Indice.Features.Workers.Server/Endpoints/WorkerDashboardValidators.cs`
- `ScheduledTaskInfo.CronExpression`, `QueueInfo.HandlerType`/`PollingInterval`/`InstanceCount`/`MaxRetryCount`, `QueueMessageDetails.MaxRetryCount` are never populated by the service. Planned, or dead? — `src/Indice.Features.Workers.Server/Models/`
- Who is the "Officer", and should the dashboard support several worker databases per organisation (`TODO.md` "Direction")? — `src/Indice.Features.Workers.UI/TODO.md`
