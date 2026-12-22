# Indice.Extensions.Configuration.Database · v8.64.1 · NuGet: Indice.Extensions.Configuration.Database
<!-- generated:start -->
**Depends on:** Indice.EntityFrameworkCore (plus `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.AspNetCore.Hosting` 2.3.x)
**Register:** `src/Indice.Extensions.Configuration.Database/DatabaseConfigurationExtensions.cs` (namespace `Microsoft.AspNetCore.Hosting`):
- `builder.WebHost.AddDatabaseSettings<TContext>((options, configuration) => ...)` on `IWebHostBuilder`, or `builder.AddDatabaseSettings<TContext>(...)` on `IHostApplicationBuilder`
- `AddDatabaseSettingsDefaults([configureAction])`: built-in internal `DefaultAppSettingsDbContext`, connection string `AppSettingsDb`, 30 s reload
- Identity wrapper: `IWebHostBuilder.AddDatabaseSettings()` → `ExtendedIdentityDbContext<User, Role>` + `IdentityDb` (`src/Indice.Features.Identity.Server/Extensions/WebHostBuilderExtensions.cs`)
**Options:** `EntityConfigurationOptions` (code only, no config section):
- `ReloadOnInterval` (`TimeSpan?`, null = load once; must be > 0)
- `ConfigureDbContext` (`Action<DbContextOptionsBuilder>`): required in practice, because the provider builds its own context from it
**Key types:**
- `IAppSettingsDbContext`: `DbSet<DbAppSetting> AppSettings` + `SaveChangesAsync`; registered transient as your `TContext`
- `DbAppSetting`: `Key` (PK, 512) / `Value` (2048); config keys use `:` paths, case-insensitive
- `AppSettingMap` (file `Data/Mappings/DbAppSettingMap.cs`): maps to table `[config].[AppSetting]`
- `EntityConfigurationSource<TContext>`: the `IConfigurationSource`; the provider `EntityConfigurationProvider<T>` is internal
**Extension points:** implement `IAppSettingsDbContext` on your product `DbContext` and call `builder.ApplyConfiguration(new AppSettingMap())`. Done today by `IdentityDbContext<TUser,TRole>` (src/Indice.Features.Identity.Core/Data/IdentityDbContext.cs) and `RiskDbContext` (src/Indice.Features.Risk.Core/Data/RiskDbContext.cs).
**Endpoints:** none here. The admin CRUD API over `IAppSettingsDbContext` is Identity's `MapDatabaseSettings()` → `{ApiPrefix}/app-settings` (src/Indice.Features.Identity.Server/AppSettings/SettingsApi.cs).
**Tests:** none
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use it when settings must change at runtime without a redeploy: Identity admin-editable settings, and Risk rule options (`RuleOptions:{rule}:*`, written by `RuleStoreEntityFrameworkCore`).
- Put the table in the product's existing `DbContext`, so there's one connection and one migration lifecycle. Use `AddDatabaseSettingsDefaults` only for a standalone settings DB.
- Don't use it for secrets or per-request data. It's a flat key/value `IConfiguration` overlay, loaded at startup and then re-polled.

## Usage (from real code)
```csharp
public static IWebHostBuilder AddDatabaseSettings(this IWebHostBuilder builder) =>
    builder.AddDatabaseSettings<ExtendedIdentityDbContext<User, Role>>((options, configuration) => {
        options.ReloadOnInterval = TimeSpan.FromSeconds(30);
        options.ConfigureDbContext = dbBuilder => dbBuilder.UseSqlServer(configuration.GetConnectionString("IdentityDb"));
    });
```
Source: src/Indice.Features.Identity.Server/Extensions/WebHostBuilderExtensions.cs. For the Risk host, `AddDatabaseSettings<RiskDbContext>` is documented in docs/Risk-Product.md, with no in-repo host.

## Gotchas
- The provider constructs `TContext` with `Activator.CreateInstance(typeof(TContext), DbContextOptions<TContext>)`, so your context needs a public constructor that takes `DbContextOptions<TContext>`. DI and `OnConfiguring` are bypassed.
- The first load is sync-over-async during configuration build. If `CanConnectAsync()` is false, the settings are **silently empty**. Polling exceptions are swallowed (`catch { }`).
- The table isn't created by the library. With `AddDatabaseSettingsDefaults` you must create `[config].[AppSetting]` yourself. With your own context, it arrives through your migrations.
- Passing a custom `configureAction` to `AddDatabaseSettingsDefaults` **replaces** the defaults (no `AppSettingsDb`, no 30 s reload). Set `ConfigureDbContext` yourself.
- `DefaultAppSettingsDbContext` is `internal`. Only the `*Defaults` overloads can use it, and only for those does the library call `AddDbContext`.
- Database values override earlier sources only when added after them. The source is appended where `AddDatabaseSettings` runs in the configuration pipeline.
- `DbAppSetting.Value` is `string?` but mapped `IsRequired()`, so null values can't be saved.
