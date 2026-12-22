# Indice.Features.ActivityLogs · v8.64.1 · NuGet: Indice.Features.ActivityLogs
<!-- generated:start -->
**Depends on:** Indice.AspNetCore, Indice.Features.GeoIP (plus `Open.ChannelExtensions`, `Microsoft.EntityFrameworkCore.SqlServer.NetTopologySuite`)
**Register:** src/Indice.Features.ActivityLogs/ActivityLogFeatureExtensions.cs
- `services.AddActivityLogs(configuration, o => ...)` returns `IActivityLogBuilder`. Chain `.UseEntityFrameworkCoreStore(...)`, `.AddEnricher<T>()`, `.AddFilter<T>()` / `.AddFilter(Type)`, `.ListenToPlatformEvents()` / `.ListenToPlatformEvents<TConverter>()`
- `app.ActivityStoreSetup()` runs `EnsureCreated()` on `ActivityLogDbContext`
- Identity wrapper: `identityServerBuilder.AddActivityLogs(configuration, o => ...)` (`ActivityLogIdentityOptions`). Source: src/Indice.Features.Identity.Server/ActivityLog/ActivityLogsExtensions.cs
**Options:** `ActivityLogOptions` is code-only. No config section is bound, and the `IConfiguration` argument is only stored on the builder.
- `Enable` (`true`; when `false`, `AddActivityLogs` returns before it registers anything) · `Categories` (empty = keep all) · `ExcludedEnrichers` (types)
- `AnonymizePersonalData` (`false`) · `DatabaseSchema` (`"auth"`) · `ApiPrefix` (`/api`, read only by Identity's `MapActivityLogs`)
- `QueueChannelCapacity` (100) · `DequeueBatchSize` (10) · `DequeueTimeoutInMilliseconds` (1000)
- `Cleanup` (`LogCleanupOptions`): `Enable` (`false`), `RetentionDays` (90), `IntervalSeconds` (3600), `BatchSize` (4000)
**Key types:**
- `IActivityLogPublisher.PublishAsync(ActivityLogEntry)`: the entry point that producers inject
- `ActivityLogEntry` (namespace `Indice.Features.ActivityLogs.Models`): action, category, subject, resource, IP, location, `Coordinates` (`GeoPoint`), `ExtraData`
- `ActivityLogEntryFilter` / `ActivityLogEntryRequest`: query and update models for `IActivityLogStore`
- `ActivityLogDbContext` + `ActivityLogStore` (namespace `...ActivityLogs.EntityFrameworkCore`; `ActivityLogs` → table `ActivityLog` in `DatabaseSchema`), entity `DbActivityLogEntry` (`...ActivityLogs.Data`)
- `ActivityLogEntryQueue` (public singleton channel); internal hosted services `PersistLogsHostedService`, `LogCleanupHostedService`
- `ActivityLogCreatedEvent` (`...ActivityLogs.Events`, `IPlatformEvent`), published per entry by `PersistLogsHostedService`
- Built-in enrichers: `ApplicationInfoEnricher` (internal), `UserInfoEnricher`, `RequestInfoEnricher`, `DeviceEnricher`, `DeviceIdEnricher`, `LocationEnricher` (GeoIP), `AnonymizationEnricher`. Built-in filter: `CategoryFilter` (internal, `PreEnrichment`)
**Extension points:**
- `IActivityLogEntryEnricher`: `Order`, `RunType` (`ActivityLogEnricherRunType`: `Synchronous` = in-request, `Default`/`Asynchronous` = background), `ValueTask EnrichAsync(entry)`
- `IActivityLogEntryFilter`: `Phase` (`ActivityLogFilterPhase.PreEnrichment`/`PostEnrichment`, default Post), `Task<bool> Discard(entry)`
- `IActivityLogFromEventConverter.Convert(IPlatformEvent)` maps platform events to entries. Return `null` to skip. Default: `DefaultActivityLogFromEventConverter`
- `IActivityLogStore`: persistence. Default is `ActivityLogStoreNoop` (`TryAddSingleton`); `UseEntityFrameworkCoreStore` swaps in `ActivityLogStore`
**Endpoints:** none in this library. Identity maps them: `app.MapActivityLogs()` → `{ApiPrefix}/activity-logs` (policy `IdentityEndpoints.Policies.BeLogsReader`) and `{ApiPrefix}/my/activity-logs`, group `identity`. Source: src/Indice.Features.Identity.Server/ActivityLog/ActivityLogsApi.cs
**Tests:** no own project. See test/Indice.Features.Identity.Tests/ActivityLogSubjectTests.cs (`InternalsVisibleTo` Indice.Features.Identity.Tests)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| An audit trail of user or business actions with device, IP and geo context | `AddActivityLogs` + `IActivityLogPublisher` | a hand-rolled audit table + middleware |
| Turning existing `IPlatformEvent`s into audit rows | `.ListenToPlatformEvents<TConverter>()` | one event handler per event that writes logs |
| Sign-in auditing or impossible-travel detection for IdentityServer | Indice.Features.Identity.SignInLogs | this library |
| Technical or diagnostic logging | `ILogger<T>` / OpenTelemetry | this library |

Generic by design, but Identity.Server is the only consumer today. Defaults such as `DatabaseSchema = "auth"` and the "IdentityServer" wording in XML docs reflect that history. ?

## Usage (from real code)
```csharp
public static TBuilder AddActivityLogs<TBuilder>(this TBuilder builder, IConfiguration configuration, Action<ActivityLogIdentityOptions>? configure = null) where TBuilder : IIdentityServerBuilder {
    var options = new ActivityLogIdentityOptions(builder.Services, configuration);
    configure?.Invoke(options);
    builder.Services.AddActivityLogs(configuration, options.Configure);
    if (options.EnableSubjectFilter) {
        options.AddFilter<SubjectFilter>();
    }
    return builder;
}
```
Source: src/Indice.Features.Identity.Server/ActivityLog/ActivityLogsExtensions.cs. For a sample converter, see src/Indice.Features.Identity.Server/ActivityLog/IdentityEventsActivityLogConverter.cs. For a sample `PostEnrichment` filter, see src/Indice.Features.Identity.Server/ActivityLog/SubjectFilter.cs.

## Gotchas
- **Two enrichment passes.** `ActivityLogPublisher.PublishAsync` runs the `Synchronous` enrichers in the request and ignores the filter result, so the entry is always enqueued. `PersistLogsHostedService` runs the `Default | Asynchronous` enrichers and both filter phases again, and drops the entry there. Filters therefore run twice per entry.
- **Order is per pass.** `Order` sorts enrichers only within the pass their `RunType` selects. `LocationEnricher` and `AnonymizationEnricher` are `Default`, so they run in the background pass, and anonymization runs last (`int.MaxValue`).
- **Event fires before the save.** `ActivityLogCreatedEvent` is published before the batch reaches `CreateManyAsync`. Handlers can see entries that are never saved.
- **Possible feedback loop.** `ListenToPlatformEvents()` registers the open generic `ActivityLogAdapterEventHandler<>` for every `IPlatformEvent`. With `DefaultActivityLogFromEventConverter`, which converts every event, `ActivityLogCreatedEvent` itself may be logged again and again. Custom converters should return `null` for unknown events, as Identity's does. ?
- **Long-lived store scope.** The store and its `DbContext` are resolved once, from a single scope that lives as long as the host.
- **No migrations shipped.** Call `app.ActivityStoreSetup()` (EnsureCreated) or manage the schema yourself. Cleanup is provider-specific: SQL Server and PostgreSQL are supported since 8.62.0 (CHANGELOG).
- **Default enrichers and filters are found by assembly scan.** Every `IActivityLogEntryEnricher` or `IActivityLogEntryFilter` class in this assembly is registered. To drop an enricher, use `ExcludedEnrichers`. Built-in filters cannot be excluded.
- **Stale README.** It shows `EnrichAsync(entry, runType)`, `IActivityLogFromEventConverter.CanConvert(DomainEvent)` and older `IActivityLogStore` signatures, and lists `CategoryFilter` as an enricher. Trust the code.
- **Identity duplicates the builder.** Identity's `ActivityLogIdentityOptions` re-implements `UseEntityFrameworkCoreStore`, `AddEnricher`, `AddFilter` and `ListenToPlatformEvents`. A change to the builder here must be mirrored in src/Indice.Features.Identity.Server/ActivityLog/ActivityLogsExtensions.cs.
