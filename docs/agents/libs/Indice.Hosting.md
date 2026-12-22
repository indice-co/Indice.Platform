# Indice.Hosting · v8.64.1 · NuGet: Indice.Hosting
<!-- generated:start -->
**Depends on:** Indice.Services (→ Indice.Common), plus Quartz 3.x and `Microsoft.EntityFrameworkCore.SqlServer`
**Register:** `src/Indice.Hosting/WorkerHostConfiguration.cs` and `WorkPublisherConfiguration.cs` (namespace `Microsoft.Extensions.DependencyInjection`):
- Consumer and publisher: `services.AddWorkerHost(o => o.UseStoreRelational([b => b.UseSqlServer(...)]))` → `.AddJob<THandler>()` → `.WithQueueTrigger<TWorkItem>(q => ...)` | `.WithScheduleTrigger[<TState>](cron, s => ...)`
- Publish-only: `services.AddWorkPublisher(o => o.UseStoreRelational()).ForEvent<TEvent>([queueName])`
- Store and lock options: `UseStoreRelational<TContext>()` (your own context, which enables the outbox), `UseScheduledTaskStoreInMemory()`, `UseLockManagerAzure()`, `UseLockManagerInMemory()`, `UseLockManager<T>()`
- Model: `builder.ApplyWorkerConfiguration(Database.ProviderName)` in your context (`src/Indice.Hosting/Data/ModelBuilderExtensions.cs`)
**Options:**
- `WorkerHostOptions` (code): `WaitJobsToCompleteOnShutdown` (false), `RunNowPollingInterval` (15 s, null = off), `RunNowExpiration` (10 min), `JsonOptions`
- `QueueOptions`: `QueueName` (**random GUID if unset**), `PollingInterval` (300 ms), `MaxPollingInterval` (5000 ms backoff), `InstanceCount` (1), `MaxRetryCount` (3), `CleanUpInterval` (0 = off), `CleanUpBatchSize` (1000)
- `ScheduleOptions`: `CronExpression`, `Name`, `Description`, `Group`, `Singleton` (one instance across machines, using `ILockManager`)
- Config keys: `General:WorkerHostDisabled` or root `WorkerHostDisabled` (publish-only, no hosted service); connection string `WorkerDb` (the default when `UseStoreRelational` gets no action)
**Key types:**
- `IMessageQueue<T>` + `IMessageQueueExtensions` (`Enqueue(item[, TimeSpan | DateTime])`, `EnqueueRange`, `DequeueValue`): inject to publish. Implementations: `MessageQueueRelational<T>` (default relational), `MessageQueueEF<T>`, `MessageQueueNoop<T>`
- `OutboxDbContextExtensions` on `ITaskDbContext`: `AddAndEnqueue`, `AddAndEnqueueRange`, `Enqueue`, `EnqueueRange` stage messages saved by *your* `SaveChangesAsync`
- `EventDispatcherHosting` (`IEventDispatcher` over `MessageQueueFactory`): `RaiseEventAsync` into worker queues
- `TaskDbContext` (`ITaskDbContext` + `ILockDbContext`): tables `[work].[QMessage]`, `[work].[ScheduledTask]`, `[work].[Lock]`
- `LockManagerRelational` (`ILockManager` from Common) · `QMessage<T>` / `QMessageState` (`Poison`, `New`, `Dequeued`) · `ScheduledTask<TState>` / `ScheduledTaskStatus` (`Idle`, `Running`)
- `HostingConventions`: `PoisonSuffix` (`-poison`), `RunNowQueuePrefix` (`$run-now:`), `GetRunNowQueueName(taskId)`
**Extension points:**
- Job handler: a plain class with a public `Process(...)` method. The work item, DI services and `CancellationToken` are injected by the internal `TaskHandlerActivator`, which `DequeueJob<T>` / `ScheduledJob<THandler,TState>` call through Quartz.
- `ITaskDbContext` + `ILockDbContext`: implement them on your own `DbContext` for the transactional outbox.
- `IScheduledTaskStore<TState>`, `IQueueNameResolver<T>` (default `DefaultQueueNameResolver<T>`), and `WithQueueTrigger<TWorkItem, TQueueStore>()` for a custom queue store.
**Endpoints:** none. The dashboard over these tables is the Workers product: `AddWorkerEndpoints<TContext>()` / `AddWorkersEndpoints()` + `MapWorkers()` (src/Indice.Features.Workers.Server/WorkerEndpointsExtensions.cs), `UseWorkersUI()` (src/Indice.Features.Workers.UI). See docs/agents/features/Workers/ and docs/Workers-Product.md.
**Tests:** test/Indice.Hosting.Tests (`MessageQueueIntegrationTests`, `OutboxIntegrationTests`, `ScheduledTaskStoreInMemoryServiceTests`; SQL-backed)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it for in-process background work in a single host (or several hosts sharing one SQL database): queue-triggered handlers and cron jobs. Per CLAUDE.md, the same handler classes are reused by the Azure Functions workers.
- Use `AddAndEnqueue` / `dbContext.Enqueue` (outbox) when the message must commit atomically with business rows. A plain `IMessageQueue<T>.Enqueue` writes immediately on the worker's own connection.
- Don't run this worker and an Azure Functions worker against the same queue (CLAUDE.md).
- For in-process, same-request domain events use `IPlatformEventService` (Common). For Azure Storage or Service Bus queues use `IEventDispatcher` implementations from Indice.Services.
- Used by: Messages.Worker (`AddMessageJobs`) and Workers.Server (dashboard, reads the tables only).

## Usage (from real code)
```csharp
services.AddWorkerHost(options => {
        options.WaitJobsToCompleteOnShutdown = true;
        options.UseStoreRelational(builder => builder.UseSqlServer(_connectionString));
    })
    .AddJob<TestEventHandler>()
    .WithQueueTrigger<TestEvent>(options => {
        options.QueueName = QueueName;
        options.PollingInterval = 500;
        options.InstanceCount = 1;
    })
    .AddJob<TestEventHandler>()
    .WithScheduleTrigger<TestState>("0 0 2 * * ?", options => options.Name = "default-store-test-schedule");
services.AddTransient<IEventDispatcher>(sp => new EventDispatcherHosting(new MessageQueueFactory(sp)));
```
Source: test/Indice.Hosting.Tests/MessageQueueIntegrationTests.cs. In production: `AddJob<SendEmailJobHandler>().WithQueueTrigger<SendEmailEvent>(...)` in src/Indice.Features.Messages.Worker/WorkerHostBuilderExtensions.cs. Outbox context: test/Indice.Hosting.Tests/OutboxIntegrationTests.cs. Full guide: src/Indice.Hosting/README.md.

## Gotchas
- **Stores default to Noop.** Without `UseStoreRelational(...)`, queues are `MessageQueueNoop<T>` and locks are `LockManagerNoop`, so messages are silently dropped.
- **Set `QueueName` explicitly** on both sides. It defaults to a new GUID per registration, so publisher and consumer won't match. `ForEvent<T>()` defaults to the kebab-case type name.
- The `WithQueueTrigger<T>(queueName, pollingIntervalInSeconds)` overload builds a *new* `QueueOptions` inside its lambda, so both arguments are ignored (and the field is in ms, not s). Use the `Action<QueueOptions>` overload.
- `AddWorkerHost` calls `BuildServiceProvider()` at registration. `IConfiguration` must already be registered. A second call returns the first builder, and the options of the second call are ignored.
- Your own `UseStoreRelational<TContext>()` context must implement `ITaskDbContext` and `ILockDbContext`, call `ApplyWorkerConfiguration(Database.ProviderName)`, and live in the same DB as the business data for the outbox. One `AddAndEnqueueRange` call takes one event type.
- `WithScheduleTrigger<TState>` requires `TState` to have a parameterless constructor (`ScheduledJob` has `new()`). Run-now needs the relational store, and is enabled only if `ITaskDbContext` was registered inside `AddWorkerHost`'s action.
- Unresolvable `Process(...)` parameters throw (since 8.0.0). Failed messages retry `MaxRetryCount` times (default 3 since 8.0.0), then move to `{queue}-poison`, and nothing consumes the poison queue.
- 8.64.0: the queue index changed to `IX_QMessage_QueueName_Date`, so **add a migration** or run the CHANGELOG script. 8.29.0 added PostgreSQL `RowVersion` (`DbQMessagePostgreSQLMap`).
- Two public `ModelBuilderExtensions` classes exist: this one in `Microsoft.EntityFrameworkCore` (`ApplyWorkerConfiguration`) and Indice.EntityFrameworkCore's (`ApplyJsonFunctions`).
