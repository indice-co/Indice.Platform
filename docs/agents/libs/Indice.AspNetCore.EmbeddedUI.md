# Indice.AspNetCore.EmbeddedUI · v8.64.1 · NuGet: Indice.AspNetCore.EmbeddedUI
<!-- generated:start -->
**Depends on:** none (platform-wise). Needs only `Microsoft.AspNetCore.App` and `Microsoft.Extensions.FileProviders.Embedded`
**Register:** `app.UseSpaUI<TOptions>(embeddedUIRoot = "spa-ui-dist", assembly, o => ...)` or the non-generic `app.UseSpaUI(...)`: `src/Indice.AspNetCore.EmbeddedUI/SpaUIMiddlewareExtensions.cs`. Each product wraps it in its own `Use<X>UI()`
**Options:** `SpaUIOptions` (`SpaUIOptions.SectionName = "SpaUI"` exists but nothing binds it. Options come from the delegate, and `UseSpaUI` pre-fills `Authority` = `General:Authority` and `Host` = `General:Host`):
- `PathPrefix` (default `/`, a route pattern, so it may contain parameters such as `{tenantId}`), `Enabled` (default true)
- `Authority`, `ClientId` (default `spa-ui`), `Scope`, `PostLogoutRedirectUri`, `Host`, `ApiBase` (default `/api`, may be another origin)
- `DocumentTitle`, `HeadContent`. `InjectJavascript(path)` / `InjectStylesheet(path)` append to `HeadContent` (`SpaUIOptionsExtensions.cs`)
- `GenerateAntiforgeryTokens` (sets an `XSRF-TOKEN` cookie for Angular), `OnPrepareResponse` (static-file response hook)
- `ConfigureIndexParameters` (`Action<Dictionary<string,string?>>`): adds product-specific `%(Token)` replacements
- `TenantIdAccessor` (`Func<HttpContext, IDictionary<string,string>, string>`): setting it turns on multitenancy and fills `%(TenantId)` from the route values
**Built-in index.html tokens** (`SpaFileProvider.GetIndexArguments`): `%(Authority)`, `%(ClientId)`, `%(DocumentTitle)`, `%(Host)`, `%(ApiBase)`, `%(Path)`, `%(HeadContent)`, `%(Culture)`, `%(ProductVersion)`, `%(Scopes)`, `%(PostLogoutRedirectUri)`, `%(TenantId)`
**Key types:** `SpaUIOptions` (subclass per product), `SpaUIMiddleware<TOptions>`, `SpaUIMiddlewareExtensions`, `SpaUIOptionsExtensions`. `SpaFileProvider` is internal: it rewrites `index.html` on every read and expands `<script>`/`<link>` `src`/`href` globs (`*`) against the embedded files
**Extension points:** subclass `SpaUIOptions`. Set product defaults (`ClientId`, `Scope`, `DocumentTitle`) and assign `ConfigureIndexParameters` in the constructor (it is an assignable delegate, not a virtual method). Then expose `Use<X>UI(Action<XUIOptions>?)`
**Subclasses in repo:** `CasesUIOptions`, `CampaignUIOptions` (Messages), `AdminUIOptions` (Identity.AdminUI), `RisksUIOptions`, `WorkerUIOptions`, `AgentsUIOptions`
**Endpoints:** none mapped. It is middleware that matches `PathPrefix`. Any non-file path under the prefix with no matched endpoint is rewritten to `index.html` (SPA fallback)
**Tests:** none
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it in a product's `*.UI` project to ship a built Angular `dist` inside the NuGet package and reconfigure it per host at request time, without rebuilding.
- Don't use it for Razor Pages UIs (Identity.UI) or for serving the SPA from a CDN or `wwwroot`.
- Don't add a new `%(...)` token by editing this library. Add it in the product's options subclass through `ConfigureIndexParameters`.

## Usage (from real code)
```csharp
public class CasesUIOptions : SpaUIOptions {
    public List<string>? DashboardTags { get; set; }
    public CasesUIOptions() {
        ClientId = "cases-ui";
        Scope = "openid profile role email cases";
        DocumentTitle = "Cases UI";
        ConfigureIndexParameters = args => {
            args[$"%({nameof(DashboardTags)})"] = DashboardTags?.Count > 0 ? string.Join(',', DashboardTags) : null;
        };
    }
}
public static IApplicationBuilder UseCasesUI(this IApplicationBuilder builder, Action<CasesUIOptions>? optionsAction = null) =>
    builder.UseSpaUI("browser", typeof(CasesUIMiddlewareExtensions).Assembly, optionsAction);
```
Sources (trimmed): `src/Indice.Features.Cases.UI/CasesUIOptions.cs`, `src/Indice.Features.Cases.UI/CasesUIMiddlewareExtensions.cs`. Token template: `src/Indice.Features.Cases.UI/browser/index.html`.

## Gotchas
- csproj pattern (see `src/Indice.Features.Cases.UI/Indice.Features.Cases.UI.csproj`): set `<GenerateEmbeddedFilesManifest>true</GenerateEmbeddedFilesManifest>`, embed the SPA `dist` **excluding** its `index.html`, and embed the token template `browser/index.html` instead. The resource namespace is `{AssemblyName}.{embeddedUIRoot}`, with `-` replaced by `_`.
- Pass `assembly` explicitly (`typeof(XUIMiddlewareExtensions).Assembly`). The default is `Assembly.GetCallingAssembly()`, which is wrong once the call is wrapped.
- `Authority` and `Host` are dereferenced with `!`. If `General:Authority`/`General:Host` are missing and the delegate doesn't set them, serving `index.html` throws a `NullReferenceException`.
- `%(Culture)` falls back to `el` when the current culture is invariant.
- Tokens are replaced with plain `StringBuilder.Replace`. Values are not HTML-encoded, so never put user input in them.
- The middleware stores per-request `Path` and `TenantId` on the shared options instance (see open question).
- Run `Use<X>UI()` after routing/endpoint matching is possible. The fallback only rewrites when `httpContext.GetEndpoint()` is null.
