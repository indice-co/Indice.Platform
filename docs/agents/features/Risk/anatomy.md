# Risk anatomy · v8.64.1
<!-- generated:start -->
Product doc: docs/Risk-Product.md (read it for the business story; this file only maps the code).

## Projects
- **Core** `src/Indice.Features.Risk.Core`: rule engine (`RiskRule`, `RiskService`), stores, `RiskDbContext`, `AddRiskEngine()`. Refs Indice.Common, Indice.EntityFrameworkCore, Indice.Extensions.Configuration.Database, Indice.Features.GeoIP. `InternalsVisibleTo` Risk.Server.
- **Server** `src/Indice.Features.Risk.Server`: Minimal APIs `MapRisk()` (calling apps) and `MapAdminRisk<TOptions>()` (back office), `AddRiskEndpoints()`, request validator. Refs Indice.AspNetCore, Risk.Core.
- **UI** `src/Indice.Features.Risk.UI`: embeds the built SPA (`dist/risks-app`) and serves it with `UseRisksUI()` (`RisksUIOptions : SpaUIOptions`). Refs Indice.AspNetCore.EmbeddedUI (+ the `.esproj` in Debug only).
- **App** `src/Indice.Features.Risk.App`: Angular 22 SPA (npm name `risks-app`), Tailwind 4 + daisyUI 5, `@indice/ng-auth`, NSwag-generated API client.
- No Worker project, no migrations project, no host in this repo (the reference host is an external template, see Product doc §4.3).

## Domain model
- `DbRiskEvent` (table `RiskEvent`): something a subject did (`SubjectId`, `Type`, `Name`, `Amount`, `IpAddress`, `SessionId`, `SourceId`, `SourceTransId`, JSON `Data`) plus GeoIP enrichment (`Location`, `CountryIsoCode`, NTS `Point Coordinates`). Indexed on `SubjectId`, `CreatedAt`, filtered `SessionId`. — `Data/Models/DbRiskEvent.cs`
- `DbAggregateRuleExecutionResult` (table `RiskResult`): one assessment; `RiskScore`, `RiskLevel` (stored as string), `NumberOfRulesExecuted`, JSON `Results` (`DbRuleExecutionResult` per rule), optional `EventId` linking to the event recorded afterwards. — `Data/Models/DbAggregateRuleExecutionResult.cs`
- `DbAppSetting` (table from `AppSettingMap`, owned by Indice.Extensions.Configuration.Database): rule options as flattened keys `RuleOptions:{rule}:{field}`. — `Data/RiskDbContext.cs`
- In-memory: `AggregateRuleExecutionResult` / `RuleExecutionResult` (`RuleExecutionResults.cs`), `RiskModel` (request), `RiskEvent` (response DTO), `RiskRuleDto`.
- Enums: `RiskLevel` {None, Low, Medium, High}; `RiskAggregateScoreResolutionType` {Sum, Maximum}. No status lifecycle; rows are append-only except `RiskResult.EventId`.
- No navigation properties: `RiskResult.EventId` is a plain `Guid?` (no FK).

## Main flows
1. **Assess** `POST {ApiPrefix}/risk` → `RiskApiHandlers.GetRisk` → `RiskService.GetRiskAsync` (maps `RiskModel`→`DbRiskEvent` via `RiskMapper.ToRiskEvent` + GeoIP; runs every rule with `Options.Enabled`; scores/levels) → `AggregateRuleExecutionResult.ToDbAggregateExecutionRiskResult` → `RiskStoreService.CreateRiskResultAsync` → `RiskResult` row. The assessed event is **not** stored. Files: `src/Indice.Features.Risk.Server/RiskApiHandlers.cs`, `src/Indice.Features.Risk.Core/Services/RiskService.cs`.
2. **Record** `POST {ApiPrefix}/risk/events` → `RiskApiHandlers.CreateRiskEvent` → `RiskStoreService.CreateRiskEventAsync` → `RiskEvent` row; if `RiskModel.ResultId` is set, `AddEventIdToRiskResultAsync` stamps `RiskResult.EventId`. Returns 201 with no body.
3. **Scoring**: per rule, `RuleExecutionResult.{No,Low,Medium,High}Risk(...)`; missing score = upper limit of the level range; aggregate = Sum or Maximum (`RiskEngineOptions.RiskAggregateScoreResolution`); level = `RiskLevelRangeDictionary.GetRiskLevel`. File: `src/Indice.Features.Risk.Core/RuleExecutionResults.cs`.
4. **Tune a rule** `POST {ApiPrefix}/risk-rule/{ruleName}` → `AdminRuleService.UpdateRiskRuleOptionsAsync` → `RuleStoreEntityFrameworkCore.UpdateRuleOptions` (JSON → flattened `AppSetting` rows) → host's `AddDatabaseSettings<RiskDbContext>` reload → rule's `IOptionsSnapshot<TOptions>` (bound to `RuleOptions:{name}` by `RiskEngineBuilder.AddRule`). File: `src/Indice.Features.Risk.Core/Stores/RuleStoreEntityFrameworkCore.cs`.
5. **Investigate** `GET risk-events`, `risk-results`, `risk-events/session/{sessionId}`, `risk-rules`, `risk-rule/{ruleName}` → `AdminRiskApiHandlers` → `RiskStoreService` / `AdminRuleService` → stores. File: `src/Indice.Features.Risk.Server/AdminRiskApi.cs`.

## Where changes go
| To add… | Put it in | Follow this exemplar |
|---|---|---|
| an API endpoint | `Risk.Server`: route in `*Api.cs`, handler in `*ApiHandlers.cs` | `src/Indice.Features.Risk.Server/AdminRiskApi.cs` + `src/Indice.Features.Risk.Server/AdminRiskApiHandlers.cs` |
| a request validator | `Risk.Server/Validators/`, register in `AddRiskEndpoints` | `src/Indice.Features.Risk.Server/Validators/GetRiskRequestValidator.cs` |
| an entity + EF configuration + migration | `Risk.Core/Data/Models/` + `RiskDbContext.OnModelCreating`; no EF migrations — ship a SQL script in the CHANGELOG | `src/Indice.Features.Risk.Core/Data/RiskDbContext.cs`, `src/Indice.Features.Risk.Core/CHANGELOG.md` (8.63.0) |
| a service / business rule | `Risk.Core/Services/`, register in `AddRiskEngine` | `src/Indice.Features.Risk.Core/Services/RiskStoreService.cs` |
| a store (persistence seam) | interface in `Risk.Core/Abstractions/`, EF impl in `Risk.Core/Stores/`, register in `RiskEngineBuilder.AddEntityFrameworkCoreStore` | `src/Indice.Features.Risk.Core/Stores/RiskResultStoreEntityFrameworkCore.cs` |
| a risk rule (consumer code, not the library) | host project: `RiskRule` subclass + `RuleOptions` subclass + `RuleOptionsValidator<T>` | `test/Indice.Features.Risk.Tests/RiskCalculationTests.cs` (`TestRule`); fuller sample in docs/Risk-Product.md §6 |
| an event or event handler | n/a: Risk publishes and consumes no platform events (no `IPlatformEventService` usage) | none — ask before introducing one |
| an Angular page | `src/Indice.Features.Risk.App/src/app/features/<area>/` + lazy route in `app.routes.ts`; detail views as `paneRoute(...)` side panes | `src/Indice.Features.Risk.App/src/app/features/risk-results/` |
| an Angular API call | regenerate `src/Indice.Features.Risk.App/src/app/core/services/risk-api.service.ts` from `RiskApiClient.nswag` (do not hand-edit) | `src/Indice.Features.Risk.App/RiskApiClient.nswag` |

## Tests
- `test/Indice.Features.Risk.Tests`: xUnit, no fixture/base class; the constructor builds a `ServiceCollection` with `AddRiskEngine(...).AddRule<...>(...).AddEntityFrameworkCoreStore(b => b.UseInMemoryDatabase(...))`. Exemplar: `test/Indice.Features.Risk.Tests/RiskCalculationTests.cs`.
- No tests for Risk.Server endpoints, stores' filtering, or rule-options storage. Embedded SPA assets are checked by `test/Indice.EcmaScript.Tests/EcmaScriptTests.cs` (`Should_Have_Risk_Assets`).
- The Angular app has no `*.spec.ts` files.
<!-- generated:end -->
## Product-specific conventions   <!-- review -->
- **Engine options are process-global statics.** `RiskEngineOptions.RiskLevelRangeMapping` / `RiskAggregateScoreResolution` write to `internal static` fields, and `RuleExecutionResult`'s constructor reads them. Two engines (or two tests) in one process share them. — `src/Indice.Features.Risk.Core/Configuration/RiskEngineOptions.cs`
- **Rules load their own options.** `RiskRule.Options` defaults to `Enabled = false`; a rule must assign `Options` (typically from `IOptionsSnapshot<TOptions>`) or the engine skips it. The engine does **not** filter by `RuleOptions.EligibleEvents`; each rule must check it.
- **Store registration is all-or-nothing.** `AddRiskEngine` registers only a no-op `IRiskEventStore`; `IRiskResultStore` and `IRuleOptionsStore` exist only after `AddEntityFrameworkCoreStore`, and `RiskStoreService` / `AdminRuleService` (hence every endpoint) need them.
- **EF mapping is inline** in `RiskDbContext.OnModelCreating`, not `IEntityTypeConfiguration<T>` classes (platform rule says use the latter for new entities). Schema changes ship as SQL scripts in `CHANGELOG.md`, not EF migrations.
- **Admin API exposes an entity**: `GET risk-results` returns `ResultSet<DbAggregateRuleExecutionResult>` (platform rule says DTOs only).
- `RiskApi`/`RisksUIMiddlewareExtensions` live in namespace `Microsoft.AspNetCore.Builder`; `AdminRiskApi` lives in `Indice.Features.Risk.Server`.
- Services are concrete classes resolved by type (`RiskService`, `RiskStoreService`, `AdminRuleService`), registered with `AddTransient` (not `TryAdd*`).
