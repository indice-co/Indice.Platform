# Risk integration · v8.64.1 · NuGet: Indice.Features.Risk.Core, Indice.Features.Risk.Server, Indice.Features.Risk.UI
<!-- generated:start -->
Product doc: docs/Risk-Product.md (§4.3 composition, §6 configuration).

## Minimal host setup
No host exists in this repo. Engine wiring from `test/Indice.Features.Risk.Tests/RiskCalculationTests.cs`:
```csharp
services.AddRiskEngine(options => {
    options.RiskLevelRangeMapping = new RiskLevelRangeDictionary(new Dictionary<RiskLevel, IntegerRange> {
        [RiskLevel.None] = new IntegerRange(0, 0),       [RiskLevel.Low] = new IntegerRange(1, 1000),
        [RiskLevel.Medium] = new IntegerRange(1001, 2000), [RiskLevel.High] = new IntegerRange(2001, 3000)
    });
})
.AddRule<TestRule, RuleOptions, RuleOptionsValidator<RuleOptions>>("TransactionOver1000")
.AddEntityFrameworkCoreStore(builder => builder.UseInMemoryDatabase("RiskDb"));
```
Host additions (reference template, quoted in docs/Risk-Product.md §4.3; not verifiable in this repo):
```csharp
builder.WebHost.AddDatabaseSettings<RiskDbContext>((o, c) => { o.ReloadOnInterval = TimeSpan.FromSeconds(5); o.ConfigureDbContext = db => db.UseSqlServer(cs, sql => sql.UseNetTopologySuite()); });
builder.Services.AddRiskEndpoints(o => { /* optional: ApiPrefix, ApiScope, AuthenticationScheme */ });
app.UseRisksUI();                     // embedded back-office SPA
app.MapRisk();                        // POST risk, POST risk/events
app.MapAdminRisk<MyRuleOptions>();    // admin API; MyRuleOptions = your polymorphic RuleOptions base
```
- `AddEntityFrameworkCoreStore` is effectively required: without it `IRiskResultStore`/`IRuleOptionsStore` are unregistered and every endpoint fails to resolve its service.
- SQL Server needs `UseNetTopologySuite()` (`DbRiskEvent.Coordinates` is an NTS `Point`) on both the store and the settings provider.
- `AddRiskEndpoints` is optional (`MapRisk`/`MapAdminRisk` fall back to `new RiskApiOptions()`), but it is what registers `GetRiskRequestValidator` and endpoint FluentValidation.

## Options
| Class | Bound / set via | Properties |
|---|---|---|
| `RiskEngineOptions` | `AddRiskEngine(o => ...)` (code only, no config section) | `RiskLevelRangeMapping` (default None 0–1, Low 2–333, Medium 334–666, High 667–1000; overlapping ranges throw at startup), `RiskAggregateScoreResolution` (default `Sum`) |
| `RuleOptions` (+ your subclass) | config section `RuleOptions:{ruleName}` (`Constants.RuleOptionsSectionName`), bound by `AddRule` | `FriendlyName`, `Description` (both required by `RuleOptionsValidator<T>`), `Enabled` (default false), `EligibleEvents` |
| `RiskApiOptions` | `AddRiskEndpoints(o => ...)` | `ApiPrefix` (default `/api`), `ApiScope` (default `risk`, non-empty), `AuthenticationScheme` (default `Bearer`, non-empty) |
| `RisksUIOptions : SpaUIOptions` | `UseRisksUI(o => ...)` | `ApiUrl`, `Lang` (default current UI culture); defaults `ClientId = "risk-ui"`, `Scope = "openid profile role email risk"`, `DocumentTitle = "Risk UI"`; plus inherited `Authority`, `PathPrefix` (default `/`), etc. |

## Extension points
- `RiskRule` (abstract, `Abstractions/RiskRule.cs`): implement `ValueTask<RuleExecutionResult> ExecuteAsync(DbRiskEvent)`; return `RuleExecutionResult.NoRisk/LowRisk/MediumRisk/HighRisk(...)`. Register with `RiskEngineBuilder.AddRule<TRule, TOptions, TValidator>(name)` (rule = transient; names must be unique, case-insensitive). Assign `Options` (e.g. from `IOptionsSnapshot<TOptions>`) or the rule stays disabled; check `EligibleEvents` yourself.
- `RuleOptions` subclass + `RuleOptionsValidator<TOptions>` (FluentValidation, needs a parameterless ctor). For the admin API, give your options a polymorphic base with a type discriminator and register `JsonPolymorphicConverterFactory<TBase>` (see `src/Indice.Features.Risk.Core/README.md`).
- `IRiskEventStore`, `IRiskResultStore`, `IRuleOptionsStore` (`Abstractions/`): replace persistence. `IRiskEventStore.GetList(subjectId, names, startDate, endDate, filters)` is also the history query rules inject.
- `RiskDbContext` implements `IAppSettingsDbContext`, so `AddDatabaseSettings<RiskDbContext>` (Indice.Extensions.Configuration.Database) can serve rule options as `IConfiguration`.

## Events
None. Risk neither publishes nor handles `IPlatformEventService` events. Results are returned synchronously from `POST risk`; callers report what happened with `POST risk/events`.

## Authorization
- One inline policy on both route groups (`RiskApi.cs`, `AdminRiskApi.cs`): authentication scheme `RiskApiOptions.AuthenticationScheme`, authenticated user, and `User.HasScope(ApiScope) || User.IsSystemClient()`. Defaults: `RiskApiEndpoints.Scope = "risk"`, `RiskApiEndpoints.AuthenticationScheme = "Bearer"`.
- No named policies, roles or admin-only scope: any token with the `risk` scope can call the admin API, including `POST risk-rule/{ruleName}`.
- OpenAPI: group name `risk`, tags `Risk` / `AdminRisk`, security requirement `oauth2` with the configured scopes.

## Endpoints (prefix `RiskApiOptions.ApiPrefix`, default `/api`)
- `MapRisk()`: `POST risk` → `AggregateRuleExecutionResult`; `POST risk/events` → 201. Body for both: `RiskModel` (`SubjectId`, `Type` required).
- `MapAdminRisk<TOptions>()`: `GET risk-events`, `GET risk-results` (`ListOptions` + `filter` clauses, e.g. `riskLevel::eq::High`), `GET risk-events/session/{sessionId}`, `GET risk-rules`, `GET risk-rule/{ruleName}`, `POST risk-rule/{ruleName}` (body `TOptions`, 204).

## Embedding the UI
`app.UseRisksUI(o => { o.ApiUrl = "..."; o.Lang = "en"; })` (`src/Indice.Features.Risk.UI/RisksUIMiddlewareExtensions.cs`) serves the embedded `browser/index.html`, replacing `%(ApiUrl)`, `%(Lang)` plus the `SpaUIOptions` tokens (`%(Authority)`, `%(ClientId)`, `%(Scopes)`, `%(Host)`, `%(Path)`, …). The IdP needs a `risk-ui` authorization-code + PKCE client and a `risk` API resource/scope (Product doc §6 "Identity provisioning").

## Dependencies on other products
None. No ProjectReference to another vertical, and no code in `src/` outside `Indice.Features.Risk.*` calls `AddRiskEngine`, `MapRisk`, `RiskService` or the Risk HTTP API (Identity's impossible-travel detection lives in SignInLogs, independent of Risk). Shared horizontal deps: Indice.Features.GeoIP (`AddGeoIPResolver`, `IPAddressLocator`), Indice.Extensions.Configuration.Database.
<!-- generated:end -->
## Breaking-change notes   <!-- review -->
- 8.63.0: new indexes `IX_RiskEvent_CreatedAt`, `IX_RiskResult_CreatedAt`; existing databases need the SQL script in `src/Indice.Features.Risk.Core/CHANGELOG.md`.
