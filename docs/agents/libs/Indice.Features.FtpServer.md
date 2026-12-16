# Indice.Features.FtpServer · v8.64.1 · NuGet: Indice.Features.FtpServer
<!-- generated:start -->
**Depends on:** Indice.Services, for `AzureClientFactory`. Also depends on `edokan.FubarDev.FtpServer` (+ `.FileSystem.DotNet`), `Azure.Storage.Blobs`, `Azure.Identity`, `Microsoft.Extensions.Azure`, and the HealthChecks package.
**Register:** start from FubarDev's `services.AddFtpServer(ftp => ftp...)` and chain the extensions this library adds to `IFtpServerBuilder`:
- `.RunAsHostedService(o => ...)` (`FtpServerOptions`; also fixes the per-connection idle check), `.UseDotNetFileSystem(o => ...)`, `.EnableAnonymousAuthentication(o => ...)`, `.EnableNormalAuthentication(o => ...)` / `.EnableNormalAuthentication(IConfiguration)`, `.UsePassiveAddressResolution(o => ...)`. Source: src/Indice.Features.FtpServer/FtpServerFeatureExtensions.cs
- `.UseAzureBlobFileSystem(o => ...)`. Source: src/Indice.Features.FtpServer/Azure/AzureBlobExtensions.cs (namespace `FubarDev.FtpServer`)
- `.EnableConnectionTracking()` and `services.AddHealthChecks().AddFtpServer(name: "ftp", configure: o => ...)`. Source: src/Indice.Features.FtpServer/FtpServerHealthCheckExtensions.cs
**Options:** all are code-only (no section is bound), except `EnableNormalAuthentication(IConfiguration)`, which binds the section you pass.
- `AzureBlobFileSystemOptions`: `ConnectionStringName` (required; resolved by `AzureClientFactory` from `ConnectionStrings:` or a plain key), `ContainerName` (`"ftp-root"`), `RootPath` (`"/"`)
- `FtpServerAnonymousAuthenticationOptions`: `AllowAnyPassword`, `MinimumPasswordLength` (3), `WithPasswordValidator<T>()`
- `FtpServerCredentialsOptions.Credentials`: `Dictionary<string, FtpSymmetricCredentials(Username, Password, Roles?)>` + `PasswordHash` (`PBKDF2$iter$salt$hash`)
- `FtpServerHealthCheckOptions`: `DegradedFreeCapacityRatio` (0), `InspectOperatingSystemPorts` (false)
- `SimplePasvOptions` (FubarDev): `UsePassiveAddressResolution` defaults to ports 49152–49153 and sets `PromiscuousPasv = true`
**Key types:**
- `FtpServerHostedService`: runs FubarDev's `IFtpServerHost` as an `IHostedService`
- `AzureBlobFileSystemProvider` (`IFileSystemClassFactory`): a Blob Storage-backed Unix file system that uses one directory per account (`IAccountDirectoryQuery`)
- `FtpServerCredentialsMembershipProvider`: username/password checks against `FtpServerCredentialsOptions` (fixed-time compare or PBKDF2)
- `NotEmptyPasswordValidation`: the anonymous-password validator used when `AllowAnyPassword` is set
- `IFtpServerCapacityProvider.GetCapacity()` → `FtpServerCapacity` (control and data connections, PASV ports, `Available`)
- `FtpServerHealthCheck`: Unhealthy when not ready, Degraded at or below the capacity ratio
**Extension points:** FubarDev's own seams: `IAnonymousPasswordValidator` (via `WithPasswordValidator<T>()`), `IMembershipProviderAsync`, `IFileSystemClassFactory` and `IAccountDirectoryQuery`. This library adds no interfaces of its own beyond `IFtpServerCapacityProvider`.
**Endpoints:** none. You map them yourself, e.g. `app.MapHealthChecks("/health/ftp")` (see README).
**Tests:** none
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| An FTP endpoint (e.g. legacy partner file drops) in a Worker or ASP.NET Core host | FubarDev `AddFtpServer` + `.RunAsHostedService()` | a hand-hosted FubarDev `IFtpServerHost` |
| An FTP file system backed by Azure Blob Storage | `.UseAzureBlobFileSystem(...)` | a custom `IFileSystemClassFactory` |
| Load-balancer readiness and capacity for FTP | `.EnableConnectionTracking()` + `AddHealthChecks().AddFtpServer()` | custom socket counting |
| App-level file storage (no FTP protocol) | `IFileService` (Indice.Services) | this library |

No product in the repo references it and no host uses it. It is a standalone hosting add-on, not tied to any product. ? It may fit the "Hosting & background work" category better than "Cross-cutting features".

## Usage (from real code)
No consumer exists in `src/` or `test/`. The only example is in src/Indice.Features.FtpServer/README.md:
```csharp
builder.Services.AddFtpServer(ftp => ftp
       .UseAzureBlobFileSystem(options => { /* ConnectionStringName, ContainerName */ })
       .EnableAnonymousAuthentication(options => options.AllowAnyPassword = true)
       .UsePassiveAddressResolution(options => { options.PasvMinPort = 50000; options.PasvMaxPort = 50099; })
       .EnableConnectionTracking()
       .RunAsHostedService(opt => { opt.Port = 2121; opt.MaxActiveConnections = 200; }));
builder.Services.AddHealthChecks().AddFtpServer(name: "ftp", configure: o => o.DegradedFreeCapacityRatio = 0.1);
```
Source: src/Indice.Features.FtpServer/README.md (health-check section)

## Gotchas
- **Order matters for tracking.** Call `.EnableConnectionTracking()` *inside* `AddFtpServer(...)`, because it decorates the default `IPasvListenerFactory`. Without it, `AddHealthChecks().AddFtpServer()` reports no data-connection metrics.
- **Azure needs a connection string name.** `UseAzureBlobFileSystem()` without `ConnectionStringName` fails when the provider is resolved (`AzureClientFactory` throws on null or empty). The container is created if it is missing.
- **PASV defaults are tiny.** The default range is two ports (49152–49153), which allows about two concurrent passive transfers. Set a real range for production.
- **Capacity is per instance.** Probe each replica separately.
- **README is partly stale.** Its first sample uses `UseRootPerUser`, `AnonymousRootPerEmail` and `ConnectrionString`, none of which exist, and calls `EnableAnonymousAuthentication()` with no arguments, which resolves to FubarDev's overload, not this library's. The health-check sample is current.
