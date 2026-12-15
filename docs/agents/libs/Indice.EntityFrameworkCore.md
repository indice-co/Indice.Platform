# Indice.EntityFrameworkCore · v8.64.1 · NuGet: Indice.EntityFrameworkCore
<!-- generated:start -->
**Depends on:** Indice.Common (plus `Microsoft.EntityFrameworkCore.Relational`)
**Register:** no DI registration. Two model-building hooks inside your `DbContext`:
- `modelBuilder.ApplyJsonFunctions([providerName | SqlDialect])`: registers the `JsonFunctions` SQL translations (`src/Indice.EntityFrameworkCore/Functions/ModelBuilderExtensions.cs`)
- `builder.Property(x => x.Data).HasJsonConversion()` / `HasRequiredJsonConversion()` / `HasStringArrayConversion()` in an `IEntityTypeConfiguration<T>` (`src/Indice.EntityFrameworkCore/Extensions/MappingExtensions.cs`, namespace `Microsoft.EntityFrameworkCore.Metadata.Builders`)
**Options:** none
**Key types:**
- `JsonStringValueConverter<T>`: object ⇄ JSON text column using `JsonSerializerOptionDefaults` (relaxed escaping); static `SerializerOptions`
- `StringArrayValueConverter`: `string[]` ⇄ comma-separated string (`null` for empty)
- `ResultSetExtensionsAsync.ToResultSetAsync(ListOptions | page, size)`: sorts and pages an `IQueryable<T>` into `ResultSet<T>` (namespace `Indice.Types`)
- `SortByClauseExtensions.OrderBy(SortByClause, append)`: dynamic sort; JSON-path sort for columns mapped with `HasJsonConversion` (`ApplyJsonOrder`)
- `FilterClauseQueryableExtensions.Where(IEnumerable<FilterClause>)`: filters on JSON-column paths (`data.period.to::gt::(DateTime)...`)
- `JsonFunctions.JsonValue / CastToDate / CastToDouble`: EF-translatable stubs (`JSON_VALUE`/`CONVERT` on SQL Server, `jsonb_*`/`CAST` on PostgreSQL)
- `SqlDialect` (`SqlServer`, `PostgreSql`) + `SqlDialectExtensions.GetSqlDialect(providerName)`
- `DynamicExtensions` (namespace `Indice.Extensions`): expression-tree builders behind the filter/sort helpers
**Extension points:** none (static helpers only)
**Endpoints:** none
**Tests:** test/Indice.Services.Tests (`FilterClauseQueryableExtensionTests.cs`, runs against LocalDB)
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
- Use `ToResultSetAsync(options)` for every EF-backed list endpoint that returns `ResultSet<T>`. Don't hand-roll `Skip/Take` + `CountAsync`.
- Use `HasJsonConversion()` for an object or dictionary stored as a JSON text column; it also registers the column for JSON filtering and sorting.
- Use `Where(IEnumerable<FilterClause>)` only for filters *inside* a JSON column (Cases `CaseData`, Risk events). For ordinary columns, write LINQ `Where`.
- In-memory (non-EF) paging is `ResultSetExtensions.ToResultSet()` in Indice.Common, not this library.
- Used by: Agents.Core, Cases.Core, Messages.Core, Risk.Core, Identity.Core / SignInLogs (mappings), ActivityLogs, Indice.AspNetCore, Extensions.Configuration.Database.

## Usage (from real code)
```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder) {
    modelBuilder.Entity<Dummy>().Property(x => x.Data).HasJsonConversion();
    modelBuilder.Entity<Dummy>().Property(x => x.Metadata).HasJsonConversion();
    modelBuilder.ApplyJsonFunctions(Database.ProviderName);
    base.OnModelCreating(modelBuilder);
}
// query side
var filters = new List<FilterClause> { (FilterClause)"metadata.NAME::eq::Thanos" };
var items = await dbContext.Dummies.Where(filters).ToResultSetAsync(new ListOptions());
```
Source: test/Indice.Services.Tests/FilterClauseQueryableExtensionTests.cs. In production, see `query.ToResultSetAsync(options)` in src/Indice.Features.Risk.Core/Stores/RiskEventStoreEntityFrameworkCore.cs, `ApplyJsonFunctions(Database.ProviderName)` in src/Indice.Features.Cases.Core/Data/CasesDbContext.cs, and `.Where(options.Filter.Data)` in src/Indice.Features.Cases.Core/Services/AdminCaseService.cs.

## Gotchas
- Without `ApplyJsonFunctions(...)` in `OnModelCreating`, JSON filters and sorts throw at query time because `JsonFunctions.*` stubs aren't translated.
- The parameterless `ApplyJsonFunctions()` always uses the SQL Server dialect. Pass `Database.ProviderName` to support PostgreSQL. Cases does this; Messages (`CampaingsDbContext.cs`) and Risk (`RiskDbContext.cs`) don't.
- `Where(IEnumerable<FilterClause>)` treats **every** `FilterClause.Member` as `column.json.path`, so a member without a `.` throws. The `dynamicMembers` parameter is effectively ignored.
- JSON sorting relies on a static, per-CLR-type registry filled by `HasJsonConversion()` when the model is built. Sorting by a JSON path before the model is built, or on a column mapped some other way, falls back to plain property ordering.
- `ToResultSetAsync(page, size)` throws on `page <= 0`. `size == 0` returns only the count. On the last page it skips the `COUNT` query.
- `StringArrayValueConverter` joins with `,`, so values that contain commas don't round-trip.
- `HasJsonConversion` adds a value comparer that serializes on every change-tracking comparison, which is costly on large graphs. Use `AsNoTracking()` for reads.
