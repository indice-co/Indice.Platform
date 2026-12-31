# AGENTS.md

Guidance for AI coding agents working in this repository. Humans: see [`CONTRIBUTING.md`](CONTRIBUTING.md), which also covers branch names, PR titles and changelogs.

`Indice.Platform` is a suite of .NET **libraries** published to NuGet as `Indice.*` and `Indice.Features.*`. There is no application here: consumers wire the packages into their own ASP.NET Core, Worker and Azure Functions hosts. Public API changes therefore affect real consumers.

## Hard rules

- **Git is read-only.** `status`, `log`, `diff`, `show` and similar are fine. Don't commit, push, switch branches, or run anything else that changes the repository or its remote unless asked.
- **Save plans in `.claude/plans/`** as `YYYY-MM-DD-<topic>.md`. Never commit them.
- **Be deliberate about new dependencies.** First check whether .NET or an existing Indice library already covers the need. If not, explain why the package is worth adding and get agreement first.
- **Don't introduce new abstractions, layers or parallel patterns** without asking.
- **Search before you write.** Check the base libraries for an existing helper, service or base class first. Generic code belongs in a base library, not in a product.

## Layout

| Path | What |
|---|---|
| `src/Indice.*` | Base libraries: `Common`, `AspNetCore`, `AspNetCore.Builder`, `AspNetCore.EmbeddedUI`, `EntityFrameworkCore`, `Services`, `Hosting`, … |
| `src/Indice.Features.<Product>.Core` | Domain models, services, EF `DbContext` |
| `src/Indice.Features.<Product>.Server` | Minimal API endpoints (`.AspNetCore` for Messages) |
| `src/Indice.Features.<Product>.App` | Angular SPA (`.esproj`) |
| `src/Indice.Features.<Product>.UI` | Host package embedding the built SPA; subclasses `SpaUIOptions` to inject config into `index.html` at request time |
| `test/` | Test projects, mirroring `src/` |

Read the product's doc before working on it:

| Product | Doc | Watch out for |
|---|---|---|
| Identity | [`docs/Identity-Product.md`](docs/Identity-Product.md) | Duende IdentityServer 7 on `net9.0`/`net10.0`, IdentityServer4 on `net8.0`, split with `#if`: keep both compiling. `Identity.UI` is Razor Pages in two variants (`Pages/Bootstrap5`, `Pages/Tailwind`): change both. The admin SPA is `Identity.AdminUI(.App)`. |
| Messages | [`docs/Messaging-Product.md`](docs/Messaging-Product.md) | One handler per channel, in `Messages.Worker/Handlers`. `CampaignsDbContext` lives in the misspelled `CampaingsDbContext.cs`. |
| Cases | [`docs/Cases-Product.md`](docs/Cases-Product.md) | `Cases.Workflows` (Elsa 2) reaches `Cases.Server` only over HTTP: never add a project reference between them. |
| Risk | [`docs/Risk-Product.md`](docs/Risk-Product.md) | |
| Workers | [`docs/Workers-Product.md`](docs/Workers-Product.md) | Queue and task semantics belong to `Indice.Hosting`. Never run an in-process (Quartz) worker and an Azure worker against the same queue. |
| Agents ("Dex") | [`docs/Agents-Product.md`](docs/Agents-Product.md) | `net10.0` only. Uses Microsoft Agent Framework workflows, not Elsa or Quartz. Beta: expect churn. |

## Conventions

Follow Microsoft / .NET and Angular best practices. The rules below are deliberate decisions that add to or override them.
Use the Indice skills and the dotnet skills when available. The conventions below always apply, unless a skill disagrees.
Where older code differs, treat it as legacy, not as a pattern to copy.

**Language**
- Projects target `net8.0;net9.0;net10.0`. Nullable and implicit usings are on.
- Build new features for the latest supported framework first. Support older ones too when that's easy; otherwise limit the feature with `#if` and say so in the XML docs.
- Fix easy warnings in the files you touch, such as invalid XML comments. Don't suppress them or start unrelated clean-ups.
- XML docs on every public type, method and property; `<inheritdoc/>` on implementations and overrides. Keep it simple: no `<para>`, `<see>` or `<c>` unless needed.
- `System.Text.Json` only, never Newtonsoft. Use `JsonSerializerOptionDefaults.GetDefaultSettings()`, not hand-rolled options.
- Models stay plain data; behaviour goes in `*Extensions` classes.

**HTTP APIs**
- Minimal APIs, not controllers, in three layers: `*Api.cs` (routes and metadata) → `*Handlers.cs` (thin) → one `*Service` per entity (logic).
- Return `TypedResults`. List endpoints return `ResultSet<T>`, never a raw list.
- `.RequireAuthorization()` on every route group. Reuse existing named policies, not `[Authorize(Roles = "...")]`.
- Add `.WithTags`, `.WithGroupName`, `.Produces` and `.ProducesProblem` metadata, and give every endpoint `.WithName(nameof(...))` and `.WithSummary(...)`. The generated clients depend on it.
- Validate with FluentValidation, not DataAnnotations: one validator per request, applied with `.WithParameterValidation<T>()`.
- Errors are exceptions mapped to Problem Details. There is no `Result<T>`; don't invent one.
- Hosts use `IndiceWebApplicationBuilder`, which already sets up JSON, validation, Problem Details, auth, CORS and localization. Don't reconfigure those, or add Swagger, in a feature library.

**Services**
- Register with `TryAddTransient` so consumers can override. Use scoped only for per-request state.
- Each feature exposes one `AddXxx(Action<TOptions>? configure = null)`, plus `MapXxx()` for endpoints.
- Add interfaces only for real seams. Behaviour that consumers override is an interface with a default implementation.
- Features communicate through `IPlatformEventService` with `*Event` types and `IPlatformEventHandler<TEvent>`. It is in-process and not durable.

**EF Core**
- Each product owns its `DbContext`: no shared base. Inject it straight into services: no repository layer.
- Entities are `DbXxx`, DTOs are `Xxx`; never expose entities from endpoints.
- Map with `IEntityTypeConfiguration<T>`, not attributes.
- Minimise round-trips. Prefer `ExecuteUpdateAsync`/`ExecuteDeleteAsync` unless you need the loaded entities.
- Avoid using the Change tracker when not required.
- Reuse the converters and `IQueryable` extensions in `Indice.EntityFrameworkCore`.

**Angular**
- Standalone components, signals and the new control flow (`@if`, `@for`). Style with Tailwind and DaisyUI; icons from `@lucide/angular`.
- Before building a UI component, look for one in the other SPAs and adapt it.

**Versioning**
- Don't change `VersionPrefix*` in `src/Directory.Build.props` unless asked, and then only for the affected product family.

**Documentation**
- `CHANGELOG.md`: add a short entry for changes consumers should know about, in the package's own changelog if it has one. Give the essence, not every detail.
- `docs/*-Product.md`: update only when a new feature is worth mentioning, or when something documented has changed or is missing. Describe what it does, not how it is implemented.

## Tests

xUnit v3 with Moq, on Microsoft.Testing.Platform. Write minimal tests that cover actual behaviour. Avoid trivial unit tests.
Cover what you change. Prefer the shipped `*Noop` / `*InMemory` services over mocks. When real database behaviour matters, use a local SQL database (see `CampaignDatabaseCleanUpTests`), 
not the in-memory provider.

Follow the xUnit analyzer rules (`xUnit1xxx`–`xUnit3xxx`). Fix their warnings ,if it's sensible, instead of suppressing them.

## Commands

```powershell
dotnet build Indice.Platform.slnf                      # .NET only, no SPAs
dotnet build src\Indice.Common\Indice.Common.csproj    # one library
```
