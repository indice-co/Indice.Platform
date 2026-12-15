# Indice.Features.Media.AspNetCore · v8.64.1 · NuGet: Indice.Features.Media.AspNetCore
<!-- generated:start -->
**Depends on:** Indice.AspNetCore, Indice.Common (plus `Microsoft.EntityFrameworkCore.SqlServer`)
**Register:** `services.AddMediaLibrary(o => { ...; o.UseFilesAzure(); })` — src/Indice.Features.Media.AspNetCore/MediaLibraryFeatureExtensions.cs · `app.MapMediaLibrary()` — src/Indice.Features.Media.AspNetCore/MediaLibraryEndpointsExtensions.cs · Messages shortcut: `CampaignOptionsBase.UseMediaLibrary(...)` — src/Indice.Features.Messages.AspNetCore/MessageFeatureExtensions.cs
**Options:** `MediaApiOptions` (code-only, no config section; connection string `ConnectionStrings:MediaLibraryDbConnection` when `ConfigureDbContext` is null):
- `PathPrefix` (`"/"`) · `Scope` (`"media"`) · `AuthenticationScheme` (`"Bearer"`)
- `MaxFileSize` (10 MB) · `AcceptableFileExtensions` (`".png, .jpg, .gif, .webp"`) · `AllowedThumbnailSizes` (24…512, read-only set)
- `UseSoftDelete` (`true`; also adds the cleanup hosted services) · `DatabaseSchema` (`"media"`) · `ConfigureDbContext`
- Storage: `o.UseFilesLocal(...)` / `o.UseFilesAzure(...)` register a keyed `IFileService` under `KeyedServiceNames.FileServiceKey` (`"Media:FileServiceKey"`)
**Key types:**
- `MediaManager` — folder/file operations (`GetFolderContent`, `CreateFolder`, `UploadFile(s)`, `DeleteFile`, `DiscoverStructure`, …)
- `MediaDbContext` (namespace `Indice.Features.Media.Data`) — `Folders` (`DbMediaFolder`), `Files` (`DbMediaFile`), `Settings` (`DbMediaSetting`)
- DTOs `MediaFolder`, `MediaFile`, `FolderContent`, `FolderTreeStructure`, `MediaSetting`
- `MediaBaseHrefResolver.ResolveBaseHrefAsync()` — absolute media base URL (CDN setting, else `General:Host` + `DownloadFile` route)
- `MediaLibraryApi` — constants `Scope`, `AuthenticationScheme`, `Policies.BeMediaLibraryManager`
- `BeMediaLibraryManagerRequirement` / `BeMediaLibraryManagerHandler`; `AddMediaLibraryManagementPolicy(scope)`, `RequireMediaManagement()`
- `MediaLibraryExceptions.FolderNotFound/FileNotFound` (`BusinessException`); event `FolderRenameCommand` (`IPlatformEvent`)
**Extension points (all `TryAdd`, so register yours first):**
- `IMediaFileStore` / `IMediaFolderStore` — persistence (defaults: internal EF stores over `MediaDbContext`)
- `IMediaSettingService` — key/value settings (e.g. the CDN URL); `IUserNameAccessor` — audit user name (default `UserNameFromHttpContextAccessor`)
**Endpoints** (group name `media`, policy `BeMediaLibraryManager` unless noted; `{p}` = `PathPrefix`):
- `{p}/media-root/{*path}` (anonymous, output-cached 30 min) · `{p}/media/{fileGuid}.{format}` (anonymous, cached)
- `{p}/media/{fileId}` GET/PUT/DELETE · `POST {p}/media/upload` · `POST {p}/media/discover`
- `{p}/media/folders` (`structure`, `content`, list, `{folderId}` CRUD) · `{p}/media/settings` (list, `{key}` GET/PUT)
**Tests:** no own project; test/Indice.Features.Messages.Tests/MediaLibraryTests.cs (LocalDB + TestServer), MediaBaseHrefTests.cs
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| A back-office folder/file library with public permalinks | `AddMediaLibrary` + `MapMediaLibrary` | a new upload API + table |
| Absolute URLs for media inside rendered content | `MediaBaseHrefResolver` | hand-built host + path strings |
| Raw blob storage without folders/metadata | `IFileService` (Indice.Services) | this library |

Today only Messages consumes it, and authorization is tied to Messages (see Gotchas). Treat it as Messages-scoped until those couplings are removed. ?

## Usage (from real code)
```csharp
services.AddMediaLibrary(options => {
    options.PathPrefix = "/api";
    options.AcceptableFileExtensions = ".png, .jpg, .gif, .txt";
    options.Scope = Core.MessagesApi.Scope;
    options.ConfigureDbContext = (serviceProvider, dbbuilder) => dbbuilder.UseSqlServer(context.Configuration.GetConnectionString("MessagesDb"));
    options.UseFilesLocal();
});
// ...
app.UseEndpoints(e => e.MapMediaLibrary());
```
— source: test/Indice.Features.Messages.Tests/MediaLibraryTests.cs

## Gotchas
- **No storage by default**: without `UseFilesLocal`/`UseFilesAzure` the fallback is `FileServiceNoop`. `UseFilesAzure` names the container `messaging-media`, or `{ContainerName}-messaging-media`.
- **Messages-coupled authorization**: `BeMediaLibraryManagerHandler` allows only system clients, admins or role `BasicRoleNames.CampaignManager`, and the policy is fixed to the `Bearer` scheme constant (`MediaLibraryApi.AuthenticationScheme`, not `o.AuthenticationScheme`).
- **No migrations shipped**: the library never creates its schema. Messages does it in src/Indice.Features.Messages.AspNetCore/Services/DbInitializerHostedService.cs (`MigrateAsync` + `CreateTablesAsync`). Schema changes appear as raw SQL in `CHANGELOG.md`.
- SQL Server `Data` column is `image`; Npgsql (`bytea`) works only through `ConfigureDbContext`, because the package references SqlServer only.
- `AddMediaLibrary` copies only some properties into `IOptions<MediaApiOptions>`. `DatabaseSchema` goes through a `DatabaseSchemaNameResolver` singleton, and `AllowedThumbnailSizes` stays at its default.
- `UseSoftDelete = true` registers `FoldersCleanUpHostedService` + `FilesCleanUpHostedService` (60 s interval) in every host that calls `AddMediaLibrary`.
- Also registers `AddBackgroundPlatformEventService()`, `AddOutputCache()` and `AddDistributedMemoryCache()`. The host must call `app.UseOutputCache()` for the cached download routes. ?
- README is stale: it says `ApiPrefix` defaults to `/api` (actual: `PathPrefix` = `/`), lists no `.webp`, and asks you to add the `BeMediaLibraryManager` policy, which `AddMediaLibrary` already does.
- Stores (`IMediaFileStore`/`IMediaFolderStore`) are a repository-style layer that predates the "no repository pattern" rule. Don't copy that shape.
- `InternalsVisibleTo` Indice.Features.Messages.AspNetCore and Indice.Features.Messages.Tests.
