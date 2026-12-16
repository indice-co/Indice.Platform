# Identity domain · v8.64.1
Product doc: docs/Identity-Product.md
## Glossary   <!-- draft -->
- **User**: an account (`User : IdentityUser`). **Admin** flag = superuser bypassing role checks. **Blocked** = admin- or self-disabled; cannot sign in.
- **Role**: ASP.NET Identity role; platform-wide names in `BasicRoleNames` (`AdminUI*` roles drive the admin SPA).
- **Claim type**: admin-managed definition of a user claim (`ClaimType`: `Required`, `Reserved`, `UserEditable`, `Rule`, `ValueType`).
- **Client user**: link between a user and an OIDC client (`ClientUser`)?
- **MFA policy**: per-user `MfaPolicy` Optional|Enforced; falls back to `IdentityOptions:SignIn:Mfa:Policy`.
- **Authentication method**: an MFA channel offered by the UI (SMS, Email, Viber, Authenticator app, Trusted device, FIDO2; `Models/AuthenticationMethodBuilder.cs`).
- **Device**: a `UserDevice`, either a **Native** app (registered, can receive push, can authenticate with `device_authentication`) or a **Browser** (remembered for MFA).
- **Trusted device**: device the user has activated as a second factor; **pending trust activation** = trust requested, waiting for `TrustActivationDate`.
- **Trusted browser / remember MFA**: browser device whose `MfaSessionExpirationDate` skips MFA for `RememberDurationInDays`.
- **Password expiration policy**: `PasswordExpirationPolicy` Never|Monthly|Quarterly|Semesterly|Annually|Biannually (days).
- **Password history**: previous hashes in `UserPassword`, limited by `IdentityOptions:Password:PasswordHistoryLimit`.
- **Action counter / rate counter**: `UserRateCounter` per user + action name, used by `IActionRateLimiter`; reset by `ResetActionCounterEvent`.
- **Post-login requirement**: `UserActivityRequirementKind` None|RequiresAcceptanceOfTerms|RequiresMfaOnboarding|RequiresEmailVerification|RequiresPhoneNumberVerification|RequiresPasswordChange.
- **Grant types**: `delegation`, `device_authentication`, `mfa` (OTP step-up on an existing token), `urn:indice:guest`, `totp`? (`CustomGrantTypes`, `TotpConstants.GrantType`).
- **Impossible travel**: two sign-ins whose distance/time exceeds `AcceptableSpeed` km/h; flow `PromptMfa` or `DenyLogin`.
- **Sign-in log**: `DbSignInLogEntry`, event type TokenIssued|UserLoginCompleted|UserPasswordValidationCompleted, `SignInType` Interactive|NonInteractive, **Review** = flagged for admin review.
- **Security notification**: user-facing alert sent by `SecurityNotificationEventHandler` (disable with feature `DisableSecurityNotifications`).
- **Client theme**: per-client UI config stored as client property `ui-config` (`ClientPropertyKeys.ThemeConfig`).

## Status lifecycles   <!-- draft -->
- **User.Blocked**: false ⇄ true only via `ExtendedUserManager.SetBlockedAsync` (`src/Indice.Features.Identity.Core/ExtendedUserManager.cs`). Triggers: admin `PUT api/users/{userId}/block` (`Identity.Server/Manager/UserHandlers.cs`), self `PUT api/my/account/block` (`MyAccountHandlers.BlockAccount`, off when feature `DisableAccountBlocking`). Publishes `UserBlockedEvent` (grants revoked by `UserBlockedEventHandler`) or `UserUnBlockedEvent`.
- **User.PasswordExpired**: set true by admin create with `ChangePasswordAfterFirstSignIn` (`UserHandlers.cs`), by sign-in when the password is blacklisted and `ExpireBlacklistedPasswordsOnSignIn` (`ExtendedSignInManager.cs`); set false on successful `ChangePasswordAsync` (`ExtendedUserManager.cs`). `HasExpiredPassword()` also honours `PasswordExpirationDate`.
- **UserDevice trust** (`ExtendedUserManager.SetTrustedDeviceAsync` / `SetUntrustedDeviceAsync`):
  untrusted (`TrustActivationDate` null) → pending (`TrustActivationDate` = now + `TrustActivationDelay`; `DeviceTrustRequestedEvent`) → trusted (`IsTrusted` on a second call after the date). Zero delay = trusted in one call. Untrust: trusted → untrusted; refused while pending. Browser devices go straight to trusted via `UserDevice.RenewTrust` on MFA "remember me" (`ExtendedSignInManager.StoreRememberClient`).
- **User.TwoFactorPolicy**: defaulted from config at creation (`Data/Stores/ExtendedUserStore.cs`), changed by admin user update (`UserHandlers.cs`).
- **Post-login requirement chain**: `DefaultUserRequirementProvider.GetNextAsync` links all `IIdentityValidationActivity` in DI order; first non-null result wins (`IUserRequirementProvider.cs`, `IdentityValidation/IIdentityValidationActivity.cs`).

## Business rules and invariants   <!-- review -->
- Blocked users cannot sign in (`ExtendedSignInManager.CanSignInAsync`).
- Impossible travel with `DenyLogin` fails the sign-in (`ExtendedSignInManager.SignInOrTwoFactorAsync`; password grant in `Grants/ExtendedResourceOwnerPasswordValidator.cs`).
- Post-login order: terms → MFA onboarding (only if `TwoFactorEnabled == false` and policy `Enforced`) → email confirmed → phone confirmed → password not expired (`Identity.Server/Extensions/ServiceCollectionExtensions.cs` registration order).
- Terms must be re-accepted when `SignIn:TermsLastModifiedDate` is in the past and later than the user's `ConsentTermsDate` claim (`RequiresTermsAcceptanceActivity`).
- Device registration limit: user claim `max_devices_count` (`BasicClaimTypes.MaxDevicesCount`) else `User:Devices:DefaultAllowedRegisteredDevices`; `DefaultAllowedRegisteredDevices` must not exceed `MaxAllowedRegisteredDevices` (throws at startup) (`ExtendedUserManager.cs`).
- Trusted (or pending) native devices are capped by `MaxTrustedDevices`; a swap device must belong to the user and already be trusted (`SetTrustedDeviceAsync`).
- Password history keeps at most `PasswordHistoryLimit` hashes (`Data/Stores/ExtendedUserStore.cs`).
- Email domains / phone numbers on blacklists are rejected (`EmailValidation/EmailDomainBlacklistValidator.cs`, `PhoneNumberValidation/`); `EmailBlacklistedBlockedEvent`/`PhoneBlacklistedBlockedEvent` are published.
- Public registration API is off unless feature `PublicRegistration` (`MyAccountHandlers.cs`).
- `my/sign-in-logs` page size is capped at 100 (`Identity.Server/SignInLogs/SignInLogHandlers.cs`).
- With `EnforceSingleActiveSession` (net9+ only, needs server-side sessions) a new login ends other sessions (`SingleSessionLoginEventHandler.cs`).

## Open questions
- `ClientUser`: what does linking a user to a client mean in the business (ownership, allow-list)?
- Is `TotpGrantValidator` (`totp` grant) intentionally unregistered? No `AddExtensionGrantValidator<TotpGrantValidator>` exists.
- Should `PasswordExpirationPolicy` have a `NextLogin` value? `docs/Identity-Product.md` lists it; the enum does not.
- Can a browser device become "trusted" via `RenewTrust` while `MaxTrustedDevices` applies only to native devices — intended?
