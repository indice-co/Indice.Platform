# Risk domain · v8.64.1
Product doc: docs/Risk-Product.md

## Glossary   <!-- draft -->
- **Risk event** (`DbRiskEvent` / `RiskEvent`): a recorded action by a subject (login, transfer, profile change…), with amount, IP, session, free JSON `Data`, and GeoIP-derived location.
- **Risk assessment / risk result** (`AggregateRuleExecutionResult` / `DbAggregateRuleExecutionResult`): the outcome of running all enabled rules against one `RiskModel`; persisted in table `RiskResult`.
- **Rule** (`RiskRule`): a named C# check that returns a `RuleExecutionResult`; `Name` is also the unique rule id.
- **Rule execution result** (`RuleExecutionResult`): one rule's verdict: `RiskLevel`, `RiskScore`, `Reason`, `RuleName`.
- **Rule options** (`RuleOptions`): per-rule settings editable at runtime: `FriendlyName`, `Description`, `Enabled`, `EligibleEvents`, plus rule-specific thresholds in a subclass.
- **Eligible events**: event names a rule is meant for (`RuleOptions.EligibleEvents`); informational to the engine, enforced only by the rule itself.
- **Risk score**: integer on the scale defined by `RiskLevelRangeMapping`; per rule and aggregate.
- **Risk level** (`RiskLevel`): None, Low, Medium, High; derived from the score through `RiskLevelRangeDictionary`.
- **Aggregate score resolution** (`RiskAggregateScoreResolutionType`): Sum (default) or Maximum of the per-rule scores.
- **Subject** (`SubjectId`): the user/customer the event is about (XML doc: "subject (user)").
- **Type** vs **Name** of an event: `Type` is required, `Name` optional; rules in the repo match on `Name` (`TestRule` checks `Name == "Transaction"`). ? exact semantics of each
- **Source** (`SourceId`): "the Id of the source that posted the event" ? a calling application/channel
- **Source transaction** (`SourceTransId`): the caller's transaction id the event relates to.
- **Session** (`SessionId`): optional session grouping events; queryable via `GET risk-events/session/{sessionId}`.
- **System client**: a client-credentials caller recognised by `ClaimsPrincipal.IsSystemClient()`; allowed in without the `risk` scope.

## Status lifecycles   <!-- draft -->
No status enum exists. Rows are append-only, with one mutation:
- `RiskResult.EventId`: null on insert (`RiskApiHandlers.GetRisk`) → set when the caller posts `risk/events` with `ResultId` (`RiskApiHandlers.CreateRiskEvent` → `RiskStoreService.AddEventIdToRiskResultAsync` → `IRiskResultStore.AddEventIdAsync`). Evidence: `src/Indice.Features.Risk.Server/RiskApiHandlers.cs`.
- `RuleOptions.Enabled`: false by default; toggled through `POST risk-rule/{ruleName}` (`src/Indice.Features.Risk.Core/Stores/RuleStoreEntityFrameworkCore.cs`), effective after the host's settings reload.

## Business rules and invariants   <!-- review -->
- An assessment request needs `SubjectId` and `Type` (≤256 chars); `IpAddress` ≤128, `Name` ≤256. — `src/Indice.Features.Risk.Server/Validators/GetRiskRequestValidator.cs`
- Rule options must have non-empty `FriendlyName` and `Description`. — `src/Indice.Features.Risk.Core/Validators/RuleOptionsValidator.cs`
- Rule names are unique (case-insensitive); a duplicate stops startup. — `src/Indice.Features.Risk.Core/Configuration/RiskEngineBuilder.cs` (`CheckAndAddRuleName`)
- Level ranges must not overlap (checked between neighbours, ordered by level); otherwise `AddRiskEngine` throws. — `src/Indice.Features.Risk.Core/Types/RiskLevelRangeDictionary.cs`, `src/Indice.Features.Risk.Core/Extensions/IServiceCollectionExtensions.cs`
- A range's upper limit cannot be below its lower limit. — `src/Indice.Features.Risk.Core/Types/IntegerRange.cs`
- Only rules with `Options.Enabled == true` run; `NumberOfRulesExecuted` counts them. — `src/Indice.Features.Risk.Core/Services/RiskService.cs`
- A verdict with an explicit score must fall inside that level's range, else `InvalidOperationException`; a verdict without a score gets the level's upper limit. — `src/Indice.Features.Risk.Core/RuleExecutionResults.cs`
- After a rule runs, the engine re-derives its level from its score. — `src/Indice.Features.Risk.Core/Services/RiskService.cs`
- Scores below the None range map to None; above the High range map to High (so a Sum can exceed the scale and still be High). — `src/Indice.Features.Risk.Core/Types/RiskLevelRangeDictionary.cs`
- Aggregate score = sum of rule scores (null = 0), or the maximum when `Maximum` is configured. — `src/Indice.Features.Risk.Core/RuleExecutionResults.cs`
- Assessing does not store the event; only the result is stored. The event is stored when the caller posts it. — `src/Indice.Features.Risk.Server/RiskApiHandlers.cs`
- Every IP is GeoIP-resolved on mapping; coordinates are stored as SRID 4326 points. — `src/Indice.Features.Risk.Core/Services/RiskMapper.cs`
- Updating rule options overwrites submitted keys and removes `EligibleEvents` entries no longer submitted; other stale keys stay. — `src/Indice.Features.Risk.Core/Stores/RuleStoreEntityFrameworkCore.cs`
- All Risk endpoints (calling and admin) require the `risk` scope or a system client. — `src/Indice.Features.Risk.Server/RiskApi.cs`, `src/Indice.Features.Risk.Server/AdminRiskApi.cs`

## Open questions
- [business] Should the admin API (rule options updates) need more than the `risk` scope that calling apps also hold?
- [business] Should the engine enforce `EligibleEvents` centrally instead of leaving it to each rule?
- [business] Should `POST risk-rule/{ruleName}` reject names that are not registered rules? Today it writes any name.
- [business] What are the intended meanings of event `Type` vs `Name`, and of `SourceId`?
- [business] Is the assessed event meant to be stored only if the caller posts `risk/events` afterwards (so unreported assessments have no event)?
- [business] Retention/cleanup policy for `RiskEvent` and `RiskResult`? None in code.
- [business] Range boundaries are inclusive on both ends, but touching ranges (e.g. `[0,1]` and `[1,5]`) pass the overlap check. Intended?
