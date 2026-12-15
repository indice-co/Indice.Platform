# Indice.AspNetCore.Authentication.Apple · v8.64.1 · NuGet: Indice.AspNetCore.Authentication.Apple
<!-- generated:start -->
**Depends on:** none (platform-wise). Built on `Microsoft.AspNetCore.Authentication.OpenIdConnect`
**Register:** `services.AddAuthentication().AddAppleID(o => ...)`. Overloads take `(scheme, o)` and `(scheme, displayName, o)`. Defined in `src/Indice.AspNetCore.Authentication.Apple/AppleExtensions.cs` (namespace `Microsoft.Extensions.DependencyInjection`)
**Options:** `AppleOptions` (code-only, no config section):
- `TeamId`, `ServiceId` (used as OIDC `client_id`), `PrivateKey` (P8 contents), `PrivateKeyId`: **all required**. A missing one throws `ArgumentOutOfRangeException` when the scheme's options are first built
- `AppId`, `CallbackPath` (default `/signin-apple`), `SignInScheme` (default `"cookie"`), `Events` (`OpenIdConnectEvents`)
**Key types:**
- `AppleDefaults`: `AuthenticationScheme = "Apple"`, `DisplayName`, `Authority`/endpoint URLs
- `AppleTokenGenerator.CreateNewToken(...)`: builds the ES256 client-secret JWT that Apple requires (generated per code exchange)
- `AppleOptions`
**Behaviour baked in:** hybrid flow `code id_token`, no PKCE, scopes `openid email name`. The `user` form field Apple posts on first login is turned into name and email claims (`OnTokenResponseReceived`). Sign-out redirect is suppressed (Apple has no end-session endpoint). `prompt` is passed from `AuthenticationProperties.Items["prompt"]`
**Extension points:** `AppleOptions.Events` (standard `OpenIdConnectEvents`)
**Endpoints:** the OIDC callback only (`CallbackPath`)
**Tests:** none. README: `src/Indice.AspNetCore.Authentication.Apple/README.md`
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it to add "Sign in with Apple" as an external provider, typically on the Identity host next to Google, Microsoft and others.
- Don't hand-roll the Apple client-secret JWT or the hybrid-flow workarounds. They are here.
- It is a pure ASP.NET Core auth handler with no Indice product dependency, so it is safe on any host.

## Usage (from real code)
No in-repo consumer exists (no `src/` or `test/` project calls `AddAppleID`). The signature is in `src/Indice.AspNetCore.Authentication.Apple/AppleExtensions.cs`:
```csharp
services.AddAuthentication()
        .AddAppleID(o => {
            o.TeamId = "...";  o.ServiceId = "...";
            o.PrivateKey = "...";  o.PrivateKeyId = "...";
            o.SignInScheme = /* your external cookie scheme */;
        });
```

## Gotchas
- `SignInScheme` defaults to the literal `"cookie"`, which is not ASP.NET's `Cookies` and not IdentityServer's external scheme. Set it explicitly.
- `OnAuthorizationCodeReceived` and `OnRedirectToIdentityProviderForSignOut` are **always overwritten** by the library, even if you set them in `Events`. `OnRedirectToIdentityProvider` and `OnTokenResponseReceived` are set only if you left them null. If you set `OnTokenResponseReceived`, you lose the `user` name/email claim extraction.
- Loading the ECDsa private key on Azure App Service needs `WEBSITE_LOAD_USER_PROFILE=1` (README).
- Required-option validation runs lazily (inside the `AddOpenIdConnect` configure delegate), so misconfiguration shows up at the first challenge, not at startup.
