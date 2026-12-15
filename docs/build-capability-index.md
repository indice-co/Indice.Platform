---
description: Build or refresh the agent capability index for Indice.Platform (docs/agents/)
---

# Task: build the agent capability index for Indice.Platform

You are working in the Indice.Platform monorepo. Write the documentation a coding agent reads before it writes code, so it reuses platform libraries and follows each product's rules.

The repo has two kinds of code, and each gets its own kind of documentation:

- **Horizontal libraries** (Common, Services, AspNetCore, EntityFrameworkCore, Hosting, cross-cutting features). The agent's question is "does something already do this, and how do I wire it up?" Answer it with a lookup row and a card.
- **Product verticals** (Agents, Cases, Identity, Messages, Risk, Workers). The agent's question is "how does this product work, where does my change go, and what rules apply?" Answer it with a three-file folder per product, loaded only when working on that product.

This is documentation work only. **Do not modify any source, project, or build file.**

## What to produce

```
docs/agents/
  CAPABILITIES.md                 # Always loaded. Hard limit 8 KB.
  libs/<ProjectName>.md           # One card per horizontal library. Max ~80 lines.
  features/<Feature>/
    anatomy.md                    # How the product is built and where changes go. Max ~120 lines.
    integration.md                # Public contract for hosts, templates and clients. Max ~120 lines.
    domain.md                     # Vocabulary, business rules, invariants. Drafted by you, owned by humans.
    template-claude.md            # Snippet to paste into this product's runnable template CLAUDE.md.
  QUESTIONS.md                    # Everything you could not determine from code. For me to answer.
.claude/rules/features/<feature>.md   # Path-scoped pointer rule per vertical (see below).
```

## Repo facts (verify, don't assume)

- Solution: `Indice.Platform.slnx`. Libraries are in `src/`, tests in `test/`.
- Version: `src/Directory.Build.props` (`VersionPrefixBase`). All packages share it. Put it in every file header.
- Verticals follow a layering pattern: `Indice.Features.<X>.Core` (domain, services, data), `.Server` or `.AspNetCore` (endpoints, `Add*`/`Map*` registration), `.UI` (host and embedding for the SPA), `.App` (Angular SPA). Confirm this per feature and note exceptions.
- Product documentation already exists in `docs/<Feature>-Product.md`. **Link to it, don't duplicate it.**
- Angular apps live in `src/*.App/`. The shared npm dependency is `@indice/ng-auth`. Check whether any other code is shared between apps.
- Starting classification (confirm it, and move anything misplaced):
  - **Foundation**: Indice.Common, Indice.Services
  - **ASP.NET Core infrastructure**: Indice.AspNetCore, Indice.AspNetCore.Builder, Indice.AspNetCore.EmbeddedUI, Indice.AspNetCore.Authentication.*
  - **Data & configuration**: Indice.EntityFrameworkCore, Indice.Extensions.Configuration.Database
  - **Hosting & background work**: Indice.Hosting, Indice.Functions.Builder
  - **Cross-cutting features**: Indice.Features.ActivityLogs, GeoIP, GovGr, Media.AspNetCore, MultiTenancy.* / Multitenancy.*, FtpServer
  - **Product verticals**: Agents, Cases, Identity (including SignInLogs and AdminUI), Messages, Risk, Workers

## How to work (keep your context small)

1. **Enumerate cheaply first.** List every `*.csproj` under `src/` with its `PackageId`, description and `ProjectReference`s. Don't open `.cs` files yet. Then write down your classification. Also record every **vertical → vertical** `ProjectReference`; you'll need these for the report and for `integration.md`.
2. **Use subagents.** Give each horizontal category its own subagent, and **give each vertical its own subagent**. Every subagent writes its files directly, then returns only a short summary: its proposed `CAPABILITIES.md` rows and its open questions. Library source never enters your own context.
3. **For each horizontal library, read only:**
   - the `.csproj`, and any README or the top of `CHANGELOG.md`
   - `public static` extension classes: signatures of `Add*`, `Use*`, `Map*` and `Configure*`
   - `*Options` classes: property names, plus the config section name they bind to
   - public interfaces and abstract classes meant for consumers to implement, signatures only
   - endpoint mapping files, for route prefixes and groups, not handler bodies
   - XML doc `<summary>` comments on all of the above
   
   Don't read method bodies, unless that's the only way to find a config section name or a route prefix.
4. **For each vertical, read** everything in step 3 for its Core, Server/AspNetCore and UI projects, plus:
   - entity classes under `Data/` or `Models/`: names, key relationships, and status or type enums
   - state-transition logic: who sets each status value, and where (find it with grep; read only those methods)
   - authorization: policy names, scopes, roles and permission constants (e.g. `Authorization/`)
   - events published or handled (`Events/`), and any outbound calls to other verticals
   - resource files (`*.resx`), for domain vocabulary only
   - the Angular app's `src/app/` folder layout, routing and API client setup, but not component bodies
5. **Use real code for examples.** Every usage snippet and every exemplar must point to an actual file path. Find them by grepping for call sites in the verticals and in `test/`. If no consumer exists, say so.
6. **Mark guesses.** Fill "use instead of" lines, business rules and invariants only from evidence: code, XML docs, or consistent usage. Anything else is a `?` plus an entry in `QUESTIONS.md`. A wrong rule does more harm than a missing one.

## `CAPABILITIES.md` format

Only include facts an agent can't get by looking at the folder tree. No prose overview, no directory listing, no project names restated as descriptions.

```markdown
# Indice.Platform capabilities · v<version>
Library cards: docs/agents/libs/<Project>.md · Products: docs/agents/features/<X>/
Rule: before creating a new service, helper, base class or Angular service, check this list and the relevant card.
Rule: if a product needs something generic, or a second product needs it, it belongs in a horizontal library, not inside the product.

## Foundation
| Package | Solves | Entry points | Use instead of |
|---|---|---|---|

## <next horizontal category> ...

## Products
Layering: Core = domain/services/EF · Server = Add<X>Server()/Map<X>() endpoints · UI = SPA host · App = Angular SPA
Products talk to each other only through the contract in their integration.md.
| Product | Business purpose (≤12 words) | Registration | Folder |
|---|---|---|---|

## Angular (src/*.App)
Shared packages, shared conventions, and code duplicated across apps.
```

Each row is one line, around 150 characters max, naming real types and methods. If the file goes over 8 KB, shorten the "Solves" column. Never drop a row. Products get one row each; their internals do not belong in this file.

## Horizontal library card (`libs/<Project>.md`)

```markdown
# <Project> · v<version> · NuGet: <PackageId>
<!-- generated:start -->
**Depends on:** <platform project refs only>
**Register:** `builder.AddX(o => ...)` / `services.AddX()` / `app.MapX()`, with the file where it is defined
**Options:** `XOptions` (section `"X"`): key properties, one line each
**Key types:** the 5–12 public types a consumer touches, one line each
**Extension points:** interfaces or abstract classes consumers implement, and what each is for
**Endpoints:** route prefix and endpoint groups (if any)
**Tests:** test/<Project>.Tests
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
## Usage (from real code)
<snippet, ≤15 lines> — source: <path>
## Gotchas
Only what's visible in code: required call order, required options, multi-targeting quirks, breaking changes noted in the CHANGELOG.
```

## Product vertical folder (`features/<Feature>/`)

### `anatomy.md`: how it's built and where changes go

```markdown
# <Feature> anatomy · v<version>
<!-- generated:start -->
## Projects
<Core / Server / UI / App / Worker etc.>: one line each on its responsibility and what it references.
## Domain model
Main entities, one line each: purpose, key relationships, status enum values.
## Main flows
3–6 flows (e.g. "case submitted → approval → completed"). Each flow is a short chain of entry point → service → entity changes → events, with file paths.
## Where changes go
| To add… | Put it in | Follow this exemplar |
|---|---|---|
| an API endpoint | <project/folder> | <real file path> |
| an entity + EF configuration + migration | … | … |
| a service / business rule | … | … |
| an event or event handler | … | … |
| an Angular page | src/Indice.Features.<X>.App/src/app/features/<area>/… | <real folder> |
| an Angular API call | … | … |
## Tests
Test projects and the fixture or base class to use, with an exemplar test file.
<!-- generated:end -->
## Product-specific conventions   <!-- review -->
Anything this product does differently from the rest of the platform, if visible in code.
```

Pick each exemplar as the cleanest, most recent and most typical instance in this vertical. Prefer files that have tests.

### `integration.md`: the public contract for hosts, templates and clients

```markdown
# <Feature> integration · v<version> · NuGet: <packages>
<!-- generated:start -->
## Minimal host setup
The DI registration and endpoint mapping a host needs, copied from a real host or test (source path).
## Options
Every options class and its config section, with required properties marked.
## Extension points
Interfaces, base classes, workflows or handlers a client implements to customize behavior. Say what each is for and how to register it.
## Events
Events this product publishes (with payload type), and events it consumes.
## Authorization
Policies, scopes, roles and permission constants, and what each one guards.
## Embedding the UI
How the SPA is hosted or embedded (UI project, routes, configuration).
## Dependencies on other products
Vertical → vertical references and what each is used for. Write "none" if there are none.
<!-- generated:end -->
## Breaking-change notes   <!-- review -->
```

Clients' agents will read this file too. Keep it to the public surface, never internals.

### `domain.md`: vocabulary and business rules (human-owned)

Here you only draft. Humans own this file.

```markdown
# <Feature> domain · v<version>
Product doc: docs/<Feature>-Product.md
## Glossary   <!-- draft -->
Domain terms from entity names, enums and resx resources, one line each. Mark any term whose meaning you inferred with `?`.
## Status lifecycles   <!-- draft -->
For each status enum: allowed transitions, and who or what triggers them, with file paths as evidence.
## Business rules and invariants   <!-- review -->
Only rules you can point to in code (validation, guards, policy checks), each with its file path.
## Open questions
Rules you suspect but couldn't confirm. Mirror them into QUESTIONS.md.
```

Keep it under ~100 lines. Don't copy anything from the Product doc; link to it instead.

### `template-claude.md`: snippet for the runnable template

A block of 5–10 lines I'll paste into this product's runnable template `CLAUDE.md`, so the agent there always has this product's context:

```markdown
## Platform context (<Feature>, v<version>)
@<platform-root>/docs/agents/CAPABILITIES.md
@<platform-root>/docs/agents/features/<Feature>/anatomy.md
@<platform-root>/docs/agents/features/<Feature>/domain.md
Read integration.md before changing host setup or implementing an extension point:
<platform-root>/docs/agents/features/<Feature>/integration.md
```

Leave `<platform-root>` as a literal placeholder; I'll fill it in per template.

### `.claude/rules/features/<feature>.md`: path-scoped pointer for monorepo work

```markdown
---
paths:
  - "src/Indice.Features.<X>.*/**"
  - "test/Indice.Features.<X>*/**"
---
Working on <Feature>: before editing, read docs/agents/features/<Feature>/anatomy.md and domain.md.
Use other products only through their integration.md contract. Generic code belongs in a horizontal library.
```

Keep each rule under 10 lines. It points to the docs; it does not repeat them.

## If the files already exist (refresh mode)

- Regenerate everything between `<!-- generated:start -->` and `<!-- generated:end -->`, and update the version.
- **Never overwrite** anything outside those markers. In `domain.md`, only add new glossary terms and new open questions. Never rewrite rules a human has edited.
- If generated facts now contradict a human-written section, add the conflict to `QUESTIONS.md` instead of editing the section.

## Before you finish, verify

- `wc -c docs/agents/CAPABILITIES.md` is ≤ 8192 bytes.
- Every type, method, policy name and file path you named actually exists. Grep for each one, and fix or remove any that don't.
- Every horizontal project in `src/` has exactly one row and one card.
- Every product has one row and all four files in `features/<Feature>/`, plus its rule file.
- Every "Where changes go" row has a real exemplar path.
- `git status` shows changes only under `docs/agents/` and `.claude/rules/features/`.

## Report back

A short summary that covers:
- cards and product folders written, and the final size of `CAPABILITIES.md`
- any classification changes you made
- the top 5 questions from `QUESTIONS.md`, with business-rule questions first
- every vertical → vertical dependency, and whether it goes through a public contract or reaches into another product's Core
- **promotion candidates**: generic code living inside a product that looks like it belongs in a horizontal library (helpers, base classes, Angular services repeated across apps)
- duplicated functionality across horizontal libraries
