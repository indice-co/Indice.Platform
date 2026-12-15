# Identity integration · v8.64.1 · NuGet: Indice.Features.Identity.Core, Indice.Features.Identity.Server, Indice.Features.Identity.SignInLogs, Indice.Features.Identity.UI, Indice.Features.Identity.AdminUI
<!-- generated:start -->
## Minimal host setup
No host lives in this repo; the reference host is the external `Indice.IdentityPages` template. Trimmed wiring, source: `docs/Identity-Product.md` §4.3 (every call verified to exist in `src/`).
```csharp
builder.Services.AddIdentityUI(builder.Configuration, o => o.EnableRegisterPage = true);       // Identity.UI
builder.Services.AddExtendedIdentityServer(builder.Configuration, builder.Environment, o => {    // Identity.Server
           o.EnableServerSideSessions = true; o.EnforceSingleActiveSession = true; })
       .AddGuestGrantValidator()                       // urn:indice:guest (opt-in)
       .AddExtendedEndpoints(o => o.DisableCache = true) // management + my/account APIs, policies, feature flags
       .AddDatabaseSettingEndpoints()                  // api/app-settings
       .AddDeviceEndpoints(o => o.UsePushNotificationsServiceAzure())
       .AddSignInLogs(o => o.UseEntityFrameworkCoreStore(db => db.UseSqlServer(cs, sql => sql.UseNetTopologySuite())))
       .IdentityBuilder
       .AddAuthenticationMethods(m => m.UseInMemoryProvider(x => x.AddSms().AddEmail().AddAuthenticatorApp()));
var app = builder.Build();
app.UseRateLimiter(); app.UseIdentityServer();
app.UseAdminUI(o => o.PathPrefix = "admin");                                                     // Identity.AdminUI
app.MapIdentityServer(); app.MapRazorPages(); app.MapMultiFactorAuthentication(); app.MapMultiFactorAuthenticationHub();
```
Connection strings read by default: `IdentityDb`, `ConfigurationDb`, `OperationalDb` (override with `ExtendedIdentityServerOptions.Configure*DbContext`).

## Options
| Options | Section / source | Key properties |
|---|---|---|
| `ExtendedIdentityServerOptions` | code (`AddExtendedIdentityServer`); `Name = "IdentityServer"` used for `IdentityServer:SigningPfxFile`, `SigningPfxPass`, `DuendeLicenseKey` | `InitialUsers`, `CustomRoles`, `CustomClaims`, `EnableServerSideSessions`, `EnforceSingleActiveSession` (both net9+ only), `Configure{Identity,Configuration,PersistedGrant}DbContext`. **Required in non-Development:** signing PFX. |
| ASP.NET `IdentityOptions` (+ extended keys) | `IdentityOptions` | Password (`PasswordHistoryLimit`, `PasswordExpirationPolicy`), `SignIn:Mfa:Policy`, `RequirePostSignin*`, `TermsLastModifiedDate`, `User:Devices:*` |
| `ExtendedEndpointOptions` | `IdentityServer:Endpoints` + action | `ApiPrefix` (`/api`), `ApiScope` (`identity`), `MapTranslations`, `DisableCache`, `PhoneNumber`, `Email`, `Avatar` |
| `SettingsApiOptions` | action (`AddDatabaseSettingEndpoints`) | `ApiPrefix`, `ApiScope` |
| `DeviceOptions` | action (`AddDeviceEndpoints`) | `DefaultTotpDeliveryChannel` |
| `SignInLogOptions` / `ImpossibleTravelOptions` / `LogCleanupOptions` | action; `Enable` / `ImpossibleTravel.Guard` default from `IdentityServer:Features:SignInLogs` / `:ImpossibleTravel` | `UseEntityFrameworkCoreStore` (**required**, else `SignInLogStoreNoop`), `AnonymizePersonalData`, `DatabaseSchema` (`auth`), `ApiPrefix`, `ApiScope`, `Cleanup.RetentionDays` (90), `ImpossibleTravel.AcceptableSpeed` (400), `FlowType` (PromptMfa/DenyLogin), `AddEnricher<T>()`, `RemoveEnricher<T>()` |
| `ActivityLogIdentityOptions` | action (`builder.AddActivityLogs(configuration, ...)`) | `UseEntityFrameworkCoreStore`, `ListenToPlatformEvents<T>()`, `EnableSubjectFilter`, `Configure` |
| `IdentityUIOptions` | code only (`AddIdentityUI`) | `EnableRegisterPage`, `EnableLocalLogin`, `AutoProvisionExternalUsers`, `ValidReturnUrls`, `EnablePasswordConfirmation`, `HomepageLinks`, … |
| `AdminUIOptions : SpaUIOptions` | action (`UseAdminUI`) | `PathPrefix` (`/`), `Authority`, `ClientId` (`idsrv-admin-ui`), `Scope`, `Lang`, `I18nAssets`, `ApiDocsUrl` |
| `TotpOptions` / `EmailBlacklistOptions` / `PhoneNumberBlacklistOptions` | `Totp` (`Totp:Phone`, `Totp:Email`) / `EmailBlacklist` / `PhoneNumberBlacklist` | code length/duration, blacklists |
| Feature flags | `IdentityServer:Features` | `IdentityServerFeatures`: `SignInLogs`, `ImpossibleTravel`, `ActivityLogs`, `DashboardMetrics`, `PublicRegistration`, `DisableSecurityNotifications`; `IdentityEndpoints.Features`: `RssFeed`, `DisableAccountBlocking` |
| Rate limiter | `IdentityServer:RateLimiter` | per-endpoint rules keyed like `login`, `forgot-password`, `register` |

## Extension points
- `IExtensionGrantValidator` (IdentityServer): new grant types; register on the `IIdentityServerBuilder`. Built-ins in `Identity.Core/Grants/`.
- `IIdentityValidationActivity` / `IdentityValidationActivityBase`: post-login requirement step; `services.AddScoped<IIdentityValidationActivity, T>()`. Runs in DI registration order after the built-ins.
- `IUserRequirementProvider<TUser>`: replace the whole post-login chain (`TryAddScoped`, so register before `AddExtendedIdentityServer`).
- `ISignInGuard<TUser>` (+ `IImpossibleTravelDetector<TUser>`): suspicious-login checks; default `SignInGuardNoOp<TUser>`. **Replaced by `SignInGuard<TUser>` when impossible travel is enabled.**
- `IResourceOwnerPasswordValidationFilter<TUser>`: extra checks in the password grant.
- `AuthenticationMethod` + `AuthenticationMethodBuilder.UseInMemoryProvider(x => x.Add<TMethod>())`, or a custom `IAuthenticationMethodProvider`.
- `ISignInLogEntryEnricher` (`SignInLogOptions.AddEnricher<T>()`), `ISignInLogStore`.
- `IActivityLogFromEventConverter` (`ListenToPlatformEvents<T>()`; built-in `IdentityEventsActivityLogConverter`).
- `IPlatformEventHandler<TEvent>`: react to any event below.
- Blacklists: `IPasswordBlacklistProvider`, `IEmailDomainBlacklistProvider`, `IPhoneNumberBlacklistProvider`. `IActionRateLimiter`, `IParsedScopeMetadataService`, `IParsedScopeNotificationService`, `IClientThemingService<TThemeConfig>`.
- UI: override any page by path in the host (`Pages/<X>.cshtml`), per-client pages under `Pages/Themes/` with `[ClientTheme("<clientId>")]` (`ClientThemeAttribute`; the README's `[IdentityUIClient]` does not exist), labels via `AddIdentityUILabelDescriber<T>()`, page models via `Base<X>Model` (see `src/Indice.Features.Identity.UI/README.md`).

## Events
Published via `IPlatformEventService` (all in `Identity.Core/Events/`, payloads `UserEventContext`, `ClientEventContext`, `UserDeviceEventContext`): `UserCreatedEvent`, `UserUpdatedEvent`, `UserDeletedEvent`, `UserBlockedEvent`, `UserUnBlockedEvent`, `UserEmailChangedEvent`, `UserNameChangedEvent`, `EmailConfirmedEvent`, `PhoneNumberConfirmedEvent`, `PasswordChangedEvent`, `PasswordSetEvent`, `AccountLockedEvent`, `ResetMfaEvent`, `ResetActionCounterEvent`, `TwoFactorPreferenceChangedEvent`, `UserLoginEvent`, `UserPasswordLoginEvent`, `UserRequestForEmailConfirmationEvent`, `SecurityNotificationEvent`, `EmailBlacklistedBlockedEvent`, `PhoneBlacklistedBlockedEvent`, `ClientCreatedEvent`, `ClientUpdatedEvent`, `ClientDeletedEvent`, `DeviceCreatedEvent`, `DeviceUpdatedEvent`, `DeviceDeletedEvent`, `DeviceTrustRequestedEvent`; SignInLogs: `SignInLogCreatedEvent`.
IdentityServer `Event`s (not platform events): `ExtendedUserLoginSuccessEvent`, `ExtendedUserLoginFailureEvent`, `UserPasswordLoginSuccessEvent`.
Consumed internally: `AccountLockedEvent`, `UserBlockedEvent`, `PasswordChangedEvent`, `PasswordSetEvent`, `UserLoginEvent`, `UserPasswordLoginEvent`, `UserNameChangedEvent`, `TwoFactorPreferenceChangedEvent`, `SecurityNotificationEvent`, `ClientUpdatedEvent`/`ClientDeletedEvent` (cache invalidation).

## Authorization
All management APIs authenticate with scheme `IdentityServerApiAccessToken` (`AddLocalApi`, expected scope `identity`). Constants: `IdentityEndpoints.Scope`, `.SubScopes`, `.Policies` (`Identity.Server/IdentityEndpoints.cs`, `Manager/IdentityEndpoints.cs`, `Mfa/IdentityEndpoints.cs`); policies registered in `AddExtendedEndpoints`. "Admin" below = `Admin` claim or system client (`IsAdmin()`/`IsSystemClient()`).

| Scope | Purpose |
|---|---|
| `identity` | API resource; required by every group (`ApiScope`) |
| `identity:users` | users, roles, dashboard |
| `identity:clients` | clients, resources |
| `identity:logs` | sign-in and activity logs |
| `identity:totp` | `api/totp` |
| `identity:users.devices.secret.read` | read a user device secret |

| Policy | Requires | Guards |
|---|---|---|
| `identity` (`IdentityEndpoints.Scope`) | scope `identity` or admin | (registered; no endpoint use found) |
| `BeAdmin` | scope `identity` + role `Administrator`/`AdminUIAdministrator` or admin | claim-type writes, `api/devices/push` |
| `BeUsersReader` / `BeUsersWriter` | `identity:users` + `AdminUIUsersReader`/`Writer` (or admin) | `api/users`, `api/roles` |
| `BeClientsReader` / `BeClientsWriter` | `identity:clients` + `AdminUIClientsReader`/`Writer` (or admin) | `api/clients`, `api/resources` |
| `BeUsersOrClientsReader` | `identity:users` + users-or-clients reader | `api/dashboard` |
| `BeLogsReader` / `BeLogsWriter` | `identity:logs` + users reader/writer | `api/sign-in-logs`, activity logs |
| `BeUserDeviceSecretReader` | `identity:users.devices.secret.read`, or `identity:users` + users reader | `api/users/{userId}/devices/{deviceId}/secrets` |
| `BeDeviceAuthenticated` | scope `identity` + `amr=device_authentication` (or admin) | `login/mfa/approve`, `login/mfa/reject` |
Inline policies: `api/app-settings` = `ApiScope` + admin; `api/my/*`, `api/account/*` = authenticated; `login/mfa/notify` = `Identity.TwoFactorUserId` cookie.
Roles (from `Indice.Common` `BasicRoleNames`): `Administrator`, `AdminUIAdministrator`, `AdminUIUsersReader`, `AdminUIUsersWriter`, `AdminUIClientsReader`, `AdminUIClientsWriter`.

## Embedding the UI
- **Admin SPA**: `app.UseAdminUI(o => ...)` serves the embedded bundle at `PathPrefix`; tokens replaced in `index.html`: `%(Authority)`, `%(ClientId)`, `%(Scopes)`, `%(Lang)`, `%(I18nAssets)`, `%(ApiDocsUrl)`, plus the `SpaUIOptions` set. Needs an OIDC client `idsrv-admin-ui` with scopes `openid profile role email identity identity:clients identity:users identity:logs`. Translations served from `{ApiPrefix}/iam-i18n.{lang}.json` when `MapTranslations`.
- **End-user pages**: `AddIdentityUI()` + `MapRazorPages()`. Choose the CSS variant with the host csproj property `<IdentityUIFrameworkVersion>Bootstrap5|Tailwind</IdentityUIFrameworkVersion>` (package `build/Indice.Features.Identity.UI.props` turns it into a `UIFrameworkAttribute` on the entry assembly; default Bootstrap5).
- **MFA hub**: `MapMultiFactorAuthenticationHub(pattern = "/mfa")`.

## Dependencies on other products
none. Identity.Server → Indice.Features.ActivityLogs and Identity.Core → Indice.Features.GeoIP are cross-cutting libs. Other products only consume Identity's tokens (string-coupled scopes/roles via `BasicRoleNames`).
<!-- generated:end -->
## Breaking-change notes   <!-- review -->
- Sign-in log enrichers are added with `SignInLogOptions.AddEnricher<T>()`; `AddSignInLogEnricher<T>()` (named in `docs/Identity-Product.md`) is private.
- Schema changes are delivered as SQL scripts in each project's `CHANGELOG.md` (e.g. Core/SignInLogs [8.62.0] indexes).
- Since 8.0.0-rc16 the TOTP API needs the `identity:totp` sub-scope on the client (`src/Indice.Features.Identity.Server/CHANGELOG.md`).
