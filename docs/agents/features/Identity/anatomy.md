# Identity anatomy · v8.64.1
<!-- generated:start -->
## Projects
- **Identity.Core**: ASP.NET Identity + IdentityServer extensions: `ExtendedUserManager<TUser>`, `ExtendedSignInManager<TUser>`, custom grants (`Grants/`), device auth (`DeviceAuthentication/`), MFA hub (`Hubs/`), platform events (`Events/`), EF contexts + mappings (`Data/`). Refs: Indice.AspNetCore, Indice.Extensions.Configuration.Database, Indice.Features.GeoIP.
- **Identity.Server**: `AddExtendedIdentityServer()` + `MapIdentityServer()`; Minimal-API management (`Manager/`), devices (`Devices/`), MFA push API (`Mfa/`), TOTP (`Totp/`), app settings (`AppSettings/`), sign-in/activity log APIs. Refs: Core, SignInLogs, ActivityLogs, Extensions.Configuration.Database.
- **Identity.SignInLogs**: IdentityServer event sink → bounded queue → enricher pipeline → `ISignInLogStore`; impossible-travel detector; cleanup hosted service. Refs: Core.
- **Identity.UI**: end-user **Razor Pages** (not Angular) in two trees, `Pages/Bootstrap5/` and `Pages/Tailwind/`; page models in `Pages/*.cs`; Vite/Tailwind asset build (needs Node). Refs: Core. Own version family `VersionPrefixIdentityUI`. See `src/Indice.Features.Identity.UI/README.md`.
- **Identity.AdminUI**: `.csproj` host embedding the admin SPA; `UseAdminUI()` + `AdminUIOptions : SpaUIOptions`. Refs: Indice.AspNetCore.EmbeddedUI (+ the `.esproj` in Debug only).
- **Identity.AdminUI.App**: Angular 22 admin SPA (`.esproj`), `oidc-client-ts` + NSwag client `src/Indice.Features.Identity.AdminUI.App/src/app/core/services/identity-api.service.ts` (generated from `identity-api.nswag`).

## Domain model
- `User : IdentityUser` (`Data/Models/User.cs`): `Admin`, `Blocked`, `PasswordExpired`, `PasswordExpirationPolicy?`, `TwoFactorPolicy` (`MfaPolicy`: Optional|Enforced); navs Roles, Claims, Logins, Devices.
- `Role : IdentityRole` (+ `Description`). Built-in role names live in `Indice.Common` `BasicRoleNames`.
- `UserDevice`: per-user device (`DevicePlatform`, `ClientType` Browser|Native, `IsTrusted`, `TrustActivationDate`, `Blocked`, `RequiresPassword`, `PnsHandle`, `MfaSessionExpirationDate`).
- `UserPassword` (password history), `UserPicture`, `UserRateCounter` (per-user action counters), `DbAppSetting` (`AppSettings`).
- Configuration store extras (`ExtendedConfigurationDbContext`): `ClaimType` (`ClaimValueType`), `ClientUser`, `ClientSecretExtended`.
- `DbSignInLogEntry` (SignInLogs, schema `auth`): `SignInLogEventType` TokenIssued|UserLoginCompleted|UserPasswordValidationCompleted, `SignInType` Interactive|NonInteractive, `Review`, NetTopologySuite `Coordinates`.
- Contexts: `ExtendedIdentityDbContext<TUser,TRole>` (conn `IdentityDb`, schema `auth`), `ExtendedConfigurationDbContext` (`ConfigurationDb`), IdentityServer operational store (`OperationalDb`), `SignInLogDbContext` (internal; configured via `SignInLogOptions.UseEntityFrameworkCoreStore`), ActivityLogs context.

## Main flows
1. **Interactive login** → `Pages/Login.cs` (`BaseLoginModel`) → `ExtendedSignInManager.CanSignInAsync` (rejects `Blocked`) → `ISignInGuard<TUser>.IsSuspiciousLogin` (impossible travel; `DenyLogin` fails the sign-in) → MFA → `IUserRequirementProvider.GetNextAsync` runs the `IIdentityValidationActivity` chain (terms → MFA onboarding → email → phone → password change; `IdentityValidation/IIdentityValidationActivity.cs`) → redirect to the required page.
2. **Token via custom grant** → `Grants/*Validator.cs` (`delegation`, `device_authentication`, `mfa`, `urn:indice:guest`; password via `ExtendedResourceOwnerPasswordValidator`) → IdentityServer token pipeline → `ExtendedTokenResponseGenerator`.
3. **Device trust** → `api/my/devices` (`Devices/DevicesApi.cs`) → `ExtendedUserManager.SetTrustedDeviceAsync` (sets `TrustActivationDate`, publishes `DeviceTrustRequestedEvent`; after the delay sets `IsTrusted`) → `SetUntrustedDeviceAsync` reverts.
4. **Admin blocks user** → `PUT api/users/{userId}/block` (`Manager/UsersApi.cs`) → `ExtendedUserManager.SetBlockedAsync` → `UserBlockedEvent` → `UserBlockedEventHandler` (revokes persisted grants via `IPersistedGrantService`).
5. **Sign-in log** → `SignInLogEventSink` (IdentityServer `IEventSink`) → `SignInLogEntryQueue` → `PersistLogsHostedService` → `SignInLogEntryEnricherAggregator` (`Enrichers/`) → `ISignInLogStore`; `LogCleanupHostedService` applies retention.
6. **Push MFA approval** → `POST login/mfa/notify` (`Mfa/MfaApi.cs`) → device answers `login/mfa/approve|reject` (policy `BeDeviceAuthenticated`) → `MultiFactorAuthenticationHub` (`/mfa`) signals the browser.

## Where changes go
| To add… | Put it in | Follow this exemplar |
|---|---|---|
| an API endpoint | `src/Indice.Features.Identity.Server/<Area>/<X>Api.cs` + `<X>Handlers.cs`; wire in `Extensions/RouterBuilderExtensions.cs` | `src/Indice.Features.Identity.Server/SignInLogs/SignInLogApi.cs` + `SignInLogHandlers.cs` (thin handlers over `ISignInLogStore`) |
| request validation | `Identity.Server/Manager/Validation/` | `src/Indice.Features.Identity.Server/Manager/Validation/ChangeUserEmailRequestValidator.cs` |
| an entity + EF configuration + schema change | `Identity.Core/Data/Models/` + `Data/Mappings/`; no migrations in repo, ship a SQL script in the project `CHANGELOG.md` | `src/Indice.Features.Identity.Core/Data/Models/UserDevice.cs` + `Data/Mappings/UserDeviceMap.cs`; script: `src/Indice.Features.Identity.Core/CHANGELOG.md` [8.62.0] |
| a service / business rule | `ExtendedUserManager` / `ExtendedSignInManager` / stores in Identity.Core | `src/Indice.Features.Identity.Core/ExtendedUserManager.cs` (`SetTrustedDeviceAsync`) |
| a post-login requirement step | `IdentityValidationActivityBase` subclass, register `AddScoped<IIdentityValidationActivity, T>()` | `src/Indice.Features.Identity.Core/IdentityValidation/IIdentityValidationActivity.cs` (`RequiresPasswordChangeActivity`) |
| an event or event handler | event: `Identity.Core/Events/`; handler: `IPlatformEventHandler<T>` in Identity.Core root, register `AddPlatformEventHandler<,>()` | `src/Indice.Features.Identity.Core/Events/UserBlockedEvent.cs`, `src/Indice.Features.Identity.Core/AccountLockedEventHandler.cs` |
| a custom grant | `Identity.Core/Grants/` + register in `Extensions/IdentityServerBuilderExtensions.cs` | `src/Indice.Features.Identity.Core/Grants/DelegationGrantValidator.cs` |
| a sign-in log enricher | `Identity.SignInLogs/Enrichers/` (auto-registered by assembly scan) | `src/Indice.Features.Identity.SignInLogs/Enrichers/RequestIdEnricher.cs` |
| an end-user page | page model `Identity.UI/Pages/<X>.cs` (`Base<X>Model`) + **both** `Pages/Bootstrap5/<X>.cshtml` and `Pages/Tailwind/<X>.cshtml` | `src/Indice.Features.Identity.UI/Pages/AddEmail.cs` + both `AddEmail.cshtml` |
| an Angular page | `src/Indice.Features.Identity.AdminUI.App/src/app/features/<area>/` + `<area>.routes.ts`, wire in `app.routes.ts` | `src/Indice.Features.Identity.AdminUI.App/src/app/features/roles/` |
| an Angular API call | regenerate `core/services/identity-api.service.ts` from `identity-api.nswag` (do not hand-edit) | `src/Indice.Features.Identity.AdminUI.App/identity-api.nswag` |

## Tests
- `test/Indice.Features.Identity.Tests` (xUnit + Moq; refs Server + SignInLogs). No shared fixture: each class builds its own `TestServer` host with EF in-memory contexts and a mock auth scheme, implementing `IAsyncLifetime`.
- API exemplar: `test/Indice.Features.Identity.Tests/UserApiTests.cs`. Grant/IdentityServer exemplar: `test/Indice.Features.Identity.Tests/CustomGrantsIntegrationTests.cs`. Unit exemplar: `test/Indice.Features.Identity.Tests/IdentityValidationActivityTests.cs`.
- `test/Indice.AspNetCore.Views` is **not** Identity.UI: it is a Razor view fixture for `Indice.AspNetCore.Tests` / `Indice.Services.Tests`.
- No SQL-backed tests and no Angular specs worth copying were found for this product.
<!-- generated:end -->
## Product-specific conventions   <!-- review -->
- **TFM-conditional IdentityServer**: Duende IdentityServer 7.x on net9.0/net10.0, `Indice.IdentityServer4` 4.1.x on net8.0 (csproj `Condition` item groups). Code switches with `#if NET9_0_OR_GREATER` (150+ sites, e.g. `Identity.Server/Extensions/ServiceCollectionExtensions.cs`, `using Duende...` vs `using IdentityServer4...`). Every change must compile on all three TFMs; build/test `-f net8.0` as well as `-f net10.0`.
- **Handlers inline logic** against `UserManager`/`RoleManager`/`DbContext` (e.g. `Manager/UserHandlers.cs`, 966 lines; `Manager/RoleHandlers.cs`). The service layer is `ExtendedUserManager`/`ExtendedSignInManager` and the `I*Store` interfaces, not per-entity `*Service` classes. For new endpoints delegate to those (as `SignInLogHandlers` does) rather than growing handlers.
- **Entity names are not `Db*`** in Core (`User`, `Role`, `UserDevice`); SignInLogs uses `DbSignInLogEntry`. Don't rename.
- **File/class name swap**: `ExtendedConfigurationDbContext` lives in `Data/ExtendedConfigurationDbContextSeedOptions.cs` and vice versa.
- **Schema changes ship as SQL scripts in CHANGELOG** (SQL Server + PostgreSQL mappings), with `EnsureCreated()` for new DBs.
- **`AddExtendedEndpoints()` configures `HttpJsonOptions`, `JsonOptions`, ProblemDetails and output cache** inside the feature lib, unlike the platform rule; don't copy that into other products.
- **Feature flags** via `Microsoft.FeatureManagement` on section `IdentityServer:Features` (`IdentityServerFeatures`, `IdentityEndpoints.Features`).
- **Rate limiting**: each UI page/endpoint opts in with `[EnableRateLimiting("<key>")]`; keys and defaults are in `AddIdentityRateLimiter` (`Identity.Server/Extensions/ServiceCollectionExtensions.cs`), overridable under `IdentityServer:RateLimiter`.
- **Authorization uses the local-API scheme** `IdentityServerApiAccessToken` (`ExtendedIdentityConstants.ApiAuthenticationScheme`), not the host's JWT defaults.

### Gotchas   <!-- review -->
- **Both IdentityServer paths must compile**: Duende-only APIs (server-side sessions, `EnforceSingleActiveSession`, `AddConfigurationStoreCache`, `X509CertificateLoader`) sit behind `#if NET9_0_OR_GREATER`; the net8.0 branch uses IdentityServer4 equivalents (`AddDotnet7CompatibleStores`, `ExtendedTokenCreationService`).
- **Mirror UI pages**: a change to `Pages/Bootstrap5/<X>.cshtml` almost always needs the same change in `Pages/Tailwind/<X>.cshtml` (same `@page` route, `@model Base<X>Model`, `[EnableRateLimiting]` key). File-name casing already differs for `MfaOnboardingverifyEmail.cshtml` (Bootstrap5) vs `MfaOnboardingVerifyEmail.cshtml` (Tailwind).
- `AddSignInLogs` builds a temporary service provider and, when impossible travel is on, **removes any earlier `ISignInGuard<TUser>` registration**; register a custom guard after it.
- `AddSignInLogs` copies options field by field into `IOptions<SignInLogOptions>`; `ImpossibleTravel.LookBackPeriodInDays` is not copied (always 14).
- `AddIdentityUI` copies options field by field in `PostConfigure`; `PictureUploadSizeLimit`, `PictureMaxSideSize`, `ShowAddEmailPrompt` are not copied, so setting them in the configure action has no effect.
- Sign-in log enrichers in `Identity.SignInLogs/Enrichers/` are picked up by assembly scan; host enrichers need `options.AddEnricher<T>()`.
- Without `UseEntityFrameworkCoreStore(...)` sign-in logs go to `SignInLogStoreNoop` silently.
- `IIdentityValidationActivity` order = DI registration order; custom activities run after the five built-ins.
