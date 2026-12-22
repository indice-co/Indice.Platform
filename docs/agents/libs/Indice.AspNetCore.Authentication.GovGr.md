# Indice.AspNetCore.Authentication.GovGr · v8.64.1 · NuGet: Indice.AspNetCore.Authentication.GovGr
<!-- generated:start -->
**Depends on:** Indice.Features.GovGr (only for the `GovGrKycScopes` constants) → Indice.Common. Built on `Microsoft.AspNetCore.Authentication.OAuth`/`OpenIdConnect`
**Register:** in `src/Indice.AspNetCore.Authentication.GovGr/GovGrExtensions.cs` (namespace `Indice.AspNetCore.Authentication.GovGr`):
- `services.AddAuthentication().AddGovGr(o => ...)`, with `(scheme, o)` and `(scheme, displayName, o)` overloads: gov.gr (GSIS) OAuth2 login through the custom `GovGrHandler`. Also registers a named HttpClient per scheme
- `.AddGovGrKyc(scheme, displayName, o => ...)`: gov.gr **KYC** as an OpenID Connect scheme (manual endpoints, no discovery)
**Options:**
- `GovGrOptions : OAuthOptions` (code-only): `Environment` (`Production` default, or `Staging`/`Stage`/`test`). Setting it recomputes the Authorization, Token and UserInformation endpoints. Also `EnableFederatedLogout` (default true), read-only `Authority`/`LogoutEndpoint`, and the standard `ClientId`/`ClientSecret`/`CallbackPath`
- Defaults applied before your delegate: `CallbackPath = /signin-govgr`, `SignInScheme = "Cookies"`, `SaveTokens = true`, `UsePkce = false`, scope `read` only
- `GovGrOptionsKyc` (code-only): `ClientId`, `ClientSecret` (**both required**), `CallbackPath` (default `/signin-govgr`), `SignInScheme` (default `Cookies`), `Environment` (`Production` / `Staging` / `Development` / `demo`, which picks the KYC host), `Scopes` (default `GovGrKycScopes.Identity`, `Income`, `ContactInfo`, `ProfessionalActivity`)
**Key types:**
- `GovGrHandler`: `OAuthHandler<GovGrOptions>` + `IAuthenticationSignOutHandler`. Parses the XML userinfo into claims and supports federated logout
- Claim mapping (internal `GovGrClaimMap`): `userid`→name, `firstname`→given_name, `lastname`→family_name, `fathername`→`father_name`, `mothername`→`mother_name`, `birthyear`→birthdate, `taxid`→`BasicClaimTypes.Tin`. Claims whose value is the GSIS literal `"null"` are dropped
- `GovGrDefaults` (`AuthenticationScheme = "GovGr"`, `DisplayName`), `GovGrScope` (`OpenId`, `Read`)
**Extension points:** standard `OAuthEvents` / `OpenIdConnectEvents` through the options
**Endpoints:** the auth callback only (`/signin-govgr` by default)
**Tests:** none for this package. `test/Indice.Features.GovGr.Tests` covers the GovGr HTTP clients
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it to let users sign in with TAXISnet (gov.gr GSIS OAuth2) as an external provider, or to run the gov.gr KYC consent flow as an auth scheme.
- Don't use it to *call* gov.gr APIs (KYC data, wallet, documents) with a token you already hold. That is the `Indice.Features.GovGr` client library.

## Usage (from real code)
No in-repo consumer exists (no `src/` or `test/` project calls `AddGovGr`/`AddGovGrKyc`). The signature is in `src/Indice.AspNetCore.Authentication.GovGr/GovGrExtensions.cs`:
```csharp
services.AddAuthentication()
        .AddGovGr(o => {
            o.ClientId = "...";  o.ClientSecret = "...";
            o.Environment = "Staging";            // test.gsis.gr, default Production
            o.SignInScheme = /* your external cookie scheme */;
        });
```

## Gotchas
- `GovGrOptions.Environment` docs mention `development` and `mock`, but the code only tells Staging (`test.gsis.gr`) from everything else (`oauth2.gsis.gr`). Development and mock resolve to **production**.
- `SignInScheme` defaults to `CookieAuthenticationDefaults.AuthenticationScheme` (`Cookies`). On an IdentityServer host, set it to the external cookie scheme.
- `GovGrDefaults.Authority` (`https://oauth2.gsis.gr`) differs from `GovGrOptions.Authority` (`https://{host}/oauth2server`). The handler uses the options.
- The KYC host names (`kycdemo.gsis.gr`, `kyc-stage.gov.gr`) are duplicated in `src/Indice.Features.GovGr/GovGrKycClient.cs`.
- `SetGovGrEndpoints` in `GovGrExtensions.cs` is dead code (private, never called).
