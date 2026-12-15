# Indice.Features.GovGr · v8.64.1 · NuGet: Indice.Features.GovGr
<!-- generated:start -->
**Depends on:** Indice.Common (plus `Duende.IdentityModel`, `Microsoft.IdentityModel.Tokens`, `System.ServiceModel.*` for the GSIS SOAP proxy)
**Register:** `services.AddGovGrClient(o => ...)`. Source: src/Indice.Features.GovGr/Configuration/ConfigurationExtensions.cs (class `GovGrKycConfigurationExtensions`, namespace `Microsoft.Extensions.DependencyInjection`)
**Options:** `GovGrOptions` (section `"GovGr"`, `GovGrOptions.Name`; bound first, then `configure` overrides it):
- `Kyc`: `Environment` (`production` (default when empty) / `staging` or `stage` / `development` or `demo` / `mock`), `ClientId`, `ClientSecret`, `RedirectUri`
- `Wallet`: `Sandbox`, `Token` · `Documents`: `ServiceName`, `Token`
- `BusinessRegistry`: `Enabled`, `BaseAddress` (GSIS RgWsPublic URL default), `Username`, `Password`, `CallersFiscalCode`
- `Bancapp`: `Environment` (`production` / `stage` (default when empty) / `mock`), `Username`, `Password`, `ClientId`
- `UseMockServices` is copied into options but never read ?
**Key types:**
- `GovGrClient` (transient): a factory with `Kyc(...)`, `Wallet(...)`, `Documents(...)`, `Bancapp(...)` and `BusinessRegistry()`. Explicit-credential overloads; the parameterless `GovGrClientExtensions` overloads read `GovGrOptions`.
- `IKycService`: `GetDataAsync(code)` → `KycPayload` (eGov-KYC token exchange + signature check); `GetAvailableScopes(localizer?)` → `List<ScopeDescription>` (sync)
- `IWalletService`: `RequestIdentificationAsync(idNumber)` → `WalletDocumentReference`; `GetIdentificationAsync(declarationId, confirmationCode, exportDocumentPdf?)` → `DocumentData`
- `IDocumentsService.PostAsync(DocumentData)` (gov.gr "dilosi" gates) · `IBusinessRegistryService.GetBusinessRegistry(fiscalCode)` → `BusinessRegistryRecord` (SOAP)
- `IBancappService.UploadFile(Stream, fileName, token)` (+ `byte[]` overload in `BancappServiceExtensions`) → `BancappGCloudUploadResponse`
- `GovGrKycScopes` (constants: `Identity`, `Income`, `ContactInfo`, `ProfessionalActivity`, `TaxIdInfo`, …) · `GovGrKycScopeDescriber` (localized en/el resx)
- `GovGrServiceException`
**Extension points:** none meant for implementation. The service interfaces exist for mocking in consumer tests.
**Endpoints:** none
**Tests:** test/Indice.Features.GovGr.Tests (`ClientCreationTests`: in-memory config + user secrets; most tests hit real or sandbox services)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| eGov-KYC data after an OAuth code flow with GSIS | `GovGrClient.Kyc(...).GetDataAsync(code)` | a hand-written token call + JWT signature check |
| gov.gr Wallet identity verification (ID number + OTP) | `GovGrClient.Wallet()` | raw HTTP to the wallet API |
| A Greek business-registry lookup by tax ID (AFM) | `GovGrClient.BusinessRegistry()` | a new WCF/SOAP client |
| Uploads to AADE Bancapp GCloud | `GovGrClient.Bancapp()` | raw HTTP + manual auth |
| Gov.gr *login* (an external OIDC provider) | Indice.AspNetCore.Authentication.GovGr | this library |

No product vertical references this library. Its only in-repo consumer is Indice.AspNetCore.Authentication.GovGr, which uses `GovGrKycScopes`. It is a standalone Greek-government integration that any host can use.

## Usage (from real code)
```csharp
var collection = new ServiceCollection()
    .AddSingleton(configuration)          // "GovGr:Kyc:Environment" = "Mock", "GovGr:Wallet:Token", ...
    .AddGovGrClient();
ServiceProvider = collection.BuildServiceProvider();
// ...
var govGR = ServiceProvider.GetRequiredService<GovGrClient>();
var data = await govGR.Kyc(clientId: null, clientSecret: null, redirectUri: null, environment: "Mock").GetDataAsync("123");
var record = await govGR.BusinessRegistry().GetBusinessRegistry("xxxxxxxxx");
```
Source: test/Indice.Features.GovGr.Tests/ClientCreationTests.cs

## Gotchas
- **`IConfiguration` must be registered first.** `AddGovGrClient` calls `services.BuildServiceProvider()` to read `IConfiguration`, so register configuration before you call it. This also builds a second container, the ASP0000 anti-pattern.
- **The business-registry SOAP client binds early.** It is built from the options captured at registration (`options.BusinessRegistry`), not from `IOptions`. Later `Configure<GovGrOptions>` calls don't affect it.
- **Environment defaults differ.** An empty `Kyc.Environment` means **production**, but an empty `Bancapp.Environment` means **stage**. Set both explicitly.
- **Side registrations.** It also calls `AddLocalization()`, `AddDistributedMemoryCache()` and `AddHttpClient()`, plus a named client `GovGrBancappClient` with `BancappAuthorizationMessageHandler`.
- **Stale README.**
  - It shows a `"KycSettings"` section with a `Clients` array. The code binds `GovGr:Kyc` with a single client.
  - It awaits `GetAvailableScopes()`, which is synchronous.
  - It calls `Bancapp().UploadFile(bytes, name)` without the required `token`.
- **Uncommon target-framework packages.** The `System.ServiceModel.*` package versions differ per TFM (8.x on net8/net9, 10.x on net10).
