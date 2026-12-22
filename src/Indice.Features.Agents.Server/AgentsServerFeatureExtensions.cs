using Indice.Features.Agents.Core;
using Indice.Features.Agents.Core.Services;
using Indice.Features.Agents.Core.Workflows;
using Indice.Features.Agents.Core.Workflows.Ingestion;
using Indice.Features.Agents.Server;
using Indice.Features.Agents.Server.Endpoints;
using Indice.Features.Agents.Server.Services;
using Indice.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Extension methods to register the Agent Server Feature on an app host</summary>
public static class AgentsServerFeatureExtensions
{

    /// <summary>
    /// Registers the Agents feature with the specified configuration options.
    /// </summary>
    /// <param name="services">The service collection to add the feature to.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="configureOptions">A delegate to configure the feature options.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddAgents(this IServiceCollection services, IConfiguration configuration, Action<AgentsServerOptions>? configureOptions = null) {
        var options = new AgentsServerOptions();
        configureOptions?.Invoke(options);
        if(configureOptions is not null) { 
            services.Configure(configureOptions);
        }
        services.AddEndpointParameterFluentValidation(typeof(AgentsServerFeatureExtensions).Assembly);
        services.AddMagicBytesValidator();
        services.AddTransient<ISourceLinkGenerator, SourceLinkGenerator>();
        services.TryAddKeyedSingleton<IMarkdownProcessor, SourceMarkdownProcessor>(SourceMarkdownProcessor.ServiceKey);
        services.AddAgentsCore(configuration, options.ConfigureAgents);
        services.AddMyProfileFeature();
        services.AddChatsFeature();
        services.AddIngestionFeature();
        services.AddUsersFeature();
        if (options.AllowAnonymousChatCreation) {
            services.AddHttpClient<IGuestTokenService, GuestTokenService>();
        }
        if (options.MapTranslations) {
            var pathPrefix = options.PathPrefix.Value?.TrimEnd('/');
            services.AddTranslationGraph(translations => {
                translations.DefaultTranslationsBaseName = "Agents.Ui.TranslationApi";
                translations.DefaultTranslationsLocation = typeof(AgentsServerFeatureExtensions).Assembly.GetName().Name!;
                translations.DefaultEndpointRoutePattern = pathPrefix + "/agents-i18n.{lang:culture}.json";
                translations.AvailableLanguagesRoutePattern = pathPrefix + "/languages";
                translations.ConfigureCachePolicy = policy => policy.Expire(TimeSpan.FromHours(24)).SetAuthorized().SetAutoTag();
            });
        }
        return services;
    }

    /// <summary>Registers the MyProfile feature: the profile orchestration service consumed by the <c>/api/my/profile</c> endpoints.</summary>
    public static IServiceCollection AddMyProfileFeature(this IServiceCollection services) {
        services.TryAddTransient<IMyProfileService, MyProfileService>();
        return services;
    }

    /// <summary>
    /// Registers the Chats feature.
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddChatsFeature(this IServiceCollection services) {
        services.TryAddTransient<IChatsService, ChatsService>();
        services.TryAddTransient<IConversationStore, ConversationStore>();
        return services;
    }

    /// <summary>
    /// Registers the Ingestion feature, including the ingestion pipeline, the documents service, the prompt suggestions service and the
    /// worker that regenerates the categories of the knowledge base (<see cref="CategoryRefreshHostedService"/>, turned off by
    /// <c>Dex:Discovery:CategoryRefresh:Enabled</c>).
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddIngestionFeature(this IServiceCollection services) {
        services.TryAddTransient<IIngestionPipeline, IngestionPipeline>();
        services.TryAddTransient<IDocumentsService, DocumentsService>();
        services.TryAddTransient<IPromptSuggestionsService, PromptSuggestionsService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, CategoryRefreshHostedService>());
        return services;
    }

    /// <summary>
    /// Registers the Users feature, including the user claims provider and the users service.
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddUsersFeature(this IServiceCollection services) {
        services.AddHttpContextAccessor();
        services.Replace(ServiceDescriptor.Transient<AgentsClaimsPrincipalSelector>(sp => {
            return () => {
                var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
                return httpContextAccessor.HttpContext?.User;
            };
        }));
        services.TryAddTransient<UserClaimsAIContextProvider>();
        services.TryAddTransient<IUsersService, UsersService>();
        return services;
    }

    /// <summary>
    /// Maps the endpoints for the Agents feature, including MyProfile, MyChats, Sources, Ingestion and the UI translations (<c>agents-i18n.{lang}.json</c>, <c>languages</c>).
    /// </summary>
    /// <param name="routes"></param>
    /// <returns></returns>
    public static IEndpointRouteBuilder MapAgents (this IEndpointRouteBuilder routes) {
        var options = routes.ServiceProvider.GetRequiredService<IOptions<AgentsOptions>>().Value;
        var serverOptions = routes.ServiceProvider.GetRequiredService<IOptions<AgentsServerOptions>>().Value;
        if (serverOptions.MapTranslations) {
            routes.MapTranslationGraph();
        }
        routes.MapMyProfile();
        routes.MapMyChats();
        routes.MapSources();
        routes.MapAgentsDiscovery();
        if (options.Ingestion.Enabled) { 
            routes.MapIngestion();
        }
        return routes;
    }


}
