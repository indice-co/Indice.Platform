# Indice.Platform capabilities · v8.64.1
Library cards: docs/agents/libs/<Project>.md · Products: docs/agents/features/<X>/
Rule: before creating a new service, helper, base class or Angular service, check this list and the relevant card.
Rule: if a product needs something generic, or a second product needs it, it belongs in a horizontal library, not inside the product.

## Foundation
| Package | Solves | Entry points | Use instead of |
|---|---|---|---|
| Indice.Common | Paging, JSON defaults, events, substrate interfaces + Noops | `ResultSet<T>`, `ListOptions`, `GetDefaultSettings()`, `IPlatformEventService` | own paging/JSON/bus |
| Indice.Services | Email/SMS/push/file/lock providers, webhooks, InMemory fakes | `AddEmailService`, `AddSmsService`, `AddFiles`, `AddPlatformEventHandler<,>` | provider SDKs |

## ASP.NET Core infrastructure
| Package | Solves | Entry points | Use instead of |
|---|---|---|---|
| Indice.AspNetCore | Endpoint validation, i18n JSON, upload limits, webhooks | `WithParameterValidation<T>()`, `AddTranslationGraph()`, `LimitUpload()`, `MapWebhooks()` | own filters |
| Indice.AspNetCore.Builder | Host defaults: JSON, ProblemDetails, auth, CORS | `IndiceWebApplicationBuilder.CreateBuilder()`, `AddWebServiceDefaults()` | vanilla `CreateBuilder` |
| Indice.AspNetCore.EmbeddedUI | Serve embedded SPA, runtime `%(Token)` index.html | `SpaUIOptions` subclass, `UseSpaUI<T>()` | per-env SPA builds |
| Indice.AspNetCore.Authentication.Apple | Sign in with Apple (OIDC, ES256 client secret) | `AddAuthentication().AddAppleID(o => ...)` | own Apple OIDC handler |
| Indice.AspNetCore.Authentication.GovGr | gov.gr (GSIS) login + KYC auth schemes | `AddGovGr(o => ...)`, `AddGovGrKyc(...)` | own GSIS OAuth handler |

## Data & configuration
| Package | Solves | Entry points | Use instead of |
|---|---|---|---|
| Indice.EntityFrameworkCore | JSON columns, ListOptions filter/sort on IQueryable, paging | `HasJsonConversion()`, `ApplyJsonFunctions()`, `ToResultSetAsync()` | manual Skip/Take |
| Indice.Extensions.Configuration.Database | IConfiguration backed by a DB AppSettings table | `AddDatabaseSettings<TCtx>()`, `IAppSettingsDbContext` | own settings table |

## Hosting & background work
| Package | Solves | Entry points | Use instead of |
|---|---|---|---|
| Indice.Hosting | Quartz queue/cron jobs, EF message queues, distributed locks | `AddWorkerHost().AddJob<T>()`, `IMessageQueue<T>`, `ILockManager` | IHostedService loops |
| Indice.Functions.Builder | Azure Functions host builder: OTel + health checks | `IndiceFunctionsApplicationBuilder.CreateBuilder()` | raw `FunctionsApplication` |

## Cross-cutting features
| Package | Solves | Entry points | Use instead of |
|---|---|---|---|
| Indice.Features.ActivityLogs | Enriched audit trail + retention (Identity-only today) | `AddActivityLogs(cfg,o)`, `IActivityLogEntryEnricher` | own audit tables |
| Indice.Features.GeoIP | Offline IP → country/city/ASN (embedded GeoLite2) | `AddGeoIPResolver()`, `IPAddressLocator.GetLocationMetadata` | external geo-IP APIs |
| Indice.Features.GovGr | Greek gov clients: KYC, Wallet, Documents, Business Registry | `AddGovGrClient()`, `GovGrClient.Kyc()/Wallet()` | raw gov.gr HTTP/SOAP |
| Indice.Features.FtpServer | Hosted FTP server on Azure Blob, credential auth, health check | `.RunAsHostedService()`, `.UseAzureBlobFileSystem()` | hand-hosted FTP |
| Indice.Features.Media.AspNetCore | Media library + permalinks (Messages-only today) | `AddMediaLibrary(o => o.UseFilesAzure())`, `MapMediaLibrary()` | new upload API/table |
| Indice.Features.Multitenancy.Core | Tenant model, store + resolution contracts | `AddMultiTenancyCore()`, `ITenantStore<T>`, `ITenantAccessor<T>` | product-local tenant model |
| Indice.Features.MultiTenancy.AspNetCore | HTTP tenant resolution + membership | `AddMultiTenancy().FromRoute/FromHeader/FromHost()`, `UseMultiTenancy()` | obsolete `UseTenantFromRoute` |
| Indice.Features.Multitenancy.Worker.Azure | Tenant for isolated Azure Functions from queue envelope | `AddMultiTenancy().FromQueueTriggerPayload()` | per-function envelope parsing |

## Products
Layering: Core = domain/services/EF · Server = Add<X>Server()/Map<X>() endpoints · UI = SPA host · App = Angular SPA
Products talk to each other only through the contract in their integration.md.
| Product | Business purpose (≤12 words) | Registration | Folder |
|---|---|---|---|
| Agents | AI agent/workflow foundation (MAF); Dex RAG chat is the reference | `AddAgents(cfg)` · `MapAgents()` · `UseAgentsUI()` (beta, net10 only) | features/Agents/ |
| Cases | JSON-schema case management driven by Elsa approval workflows | `AddCaseServer` + `MapCases` · `AddCasesWorkflow` + `UseCasesWorkflow` · `UseCasesUI` | features/Cases/ |
| Identity | OIDC/OAuth2 provider: users, MFA, devices, grants, sign-in audit | `AddExtendedIdentityServer()` + `AddIdentityUI()` · `MapIdentityServer()` · `UseAdminUI()` | features/Identity/ |
| Messages | Omnichannel campaigns: inbox, push, email, SMS | `AddMessaging()`/`MapMessaging()` · `AddMessageJobs()` or `AddMessageFunctions()` · `UseMessagesUI()` | features/Messages/ |
| Risk | Rules engine scoring events/transactions into risk levels | `AddRiskEngine().AddRule<..>()` · `MapRisk()` · `UseRisksUI()` | features/Risk/ |
| Workers | Ops dashboard for Indice.Hosting queues, schedules, locks (no Core) | `AddWorkersEndpoints()` · `MapWorkers()` · `UseWorkersUI()` | features/Workers/ |

## Angular (src/*.App)
All: standalone (no NgModule), `@angular/build`, signals, Tailwind v4 + daisyUI 5, `@lucide/angular`, `oidc-client-ts`.
Admin cohort (Cases, Identity.AdminUI, Messages, Risk): Angular 22, zone.js, `app/{core,layout,pages,ui,features}`.
Dex cohort (Agents, Workers): Angular 20, zoneless + OnPush, `app/{core/auth,core/layout,features}`, Karma specs.
Auth: `@indice/ng-auth` (`AUTH_SETTINGS`, `AuthGuardService`), except Identity.AdminUI (own `core/services/auth.service.ts`).
Zoneless apps need functional `core/auth/auth.interceptor.ts`; ng-auth's `AuthHttpInterceptor` is DI-only.
Runtime config: `core/models/settings.ts` reads `<app-root>` attrs (`%(Authority)`...) when `environment.isTemplate`.
API: NSwag `core/services/*-api.service.ts` + `*_API_BASE_URL` token (Workers: hand-written); regenerate, never hand-edit.
i18n: `@ngx-translate` from server `*-i18n.` endpoints (Cases, Messages, AdminUI); Risk/Agents/Workers English-only.
Cases forms: `@jsonforms/angular` + Tailwind renderers in `shared/jsonforms/` (not `@ajsf`).
No shared UI package: copy from Messages.App `src/app/` `ui/list/list-state.ts`, `ui/side-pane/side-pane.ts` (`paneRoute`), `ui/toast`, `ui/dialog`, `core/http/problem-details.interceptor.ts`, `layout/theme.service.ts`.
