using System.Security.Claims;
using Indice.Features.ActivityLogs;
using Indice.Features.ActivityLogs.Models;
using Indice.Security;
using Indice.Types;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Indice.Features.Identity.Server.ActivityLog;

/// <summary>The activity logs API.</summary>
public static class ActivityLogsApi
{
    /// <summary>Maps the activity logs endpoints.</summary>
    /// <param name="routes">Defines a contract for a route builder in an application. A route builder specifies the routes for an application.</param>
    public static IEndpointRouteBuilder MapActivityLogs(this IEndpointRouteBuilder routes) {
        var isFeatureRegistered = routes.ServiceProvider.GetService<ActivityLogEntryQueue>() is not null;
        var options = routes.GetEndpointOptions<ActivityLogOptions>();
        if (!isFeatureRegistered || !options.Enable) {
            return routes;
        }
        string[] allowedScopes = [IdentityEndpoints.SubScopes.Logs];

        var group = routes.MapGroup($"{options.ApiPrefix}");
        group.WithTags("ActivityLogs");
        group.WithGroupName("identity");
        group.RequireAuthorization(policy => policy
                .RequireAuthenticatedUser()
                .AddAuthenticationSchemes(IdentityEndpoints.AuthenticationScheme)
                .RequireClaim(BasicClaimTypes.Scope, allowedScopes)
            )
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
        group.WithOpenApiSecurityRequirement("oauth2", allowedScopes);

        //Activity Logs
        // GET: /api/activity-logs
        group.MapGet("activity-logs", GetActivityLogs)
             .WithName(nameof(GetActivityLogs))
             .WithSummary("Gets the list of activity logs produced by the Identity system.")
             .RequireAuthorization(IdentityEndpoints.Policies.BeLogsReader);

        // GET: /api/my/activity-logs
        group.MapGet("my/activity-logs", GetMyActivityLogs)
             .WithName(nameof(GetMyActivityLogs))
             .WithSummary("Gets the list of activity logs for the current user.")
             .RequireAuthorization(policy => policy.RequireClaim(BasicClaimTypes.Subject));

        // PATCH: /api/activity-logs/{rowId}
        group.MapPatch("activity-logs/{rowId}", PatchActivityLog)
             .WithName(nameof(PatchActivityLog))
             .WithSummary("Patches the specified log entry by updating the properties given in the request.")
             .RequireAuthorization(IdentityEndpoints.Policies.BeLogsWriter);

        return group;
    }

    internal static async Task<Ok<ResultSet<ActivityLogEntry>>> GetActivityLogs(
        IActivityLogStore activityLogStore,
        [AsParameters] ListOptions options,
        [AsParameters] ActivityLogEntryFilter filter
    ) {
        var activityLogs = await activityLogStore.ListAsync(options, filter);
        return TypedResults.Ok(activityLogs);
    }

    internal static async Task<Results<NotFound, NoContent>> PatchActivityLog(
        IActivityLogStore activityLogStore,
        Guid rowId,
        ActivityLogEntryRequest model
    ) {
        var rowsAffected = await activityLogStore.UpdateAsync(rowId, model);
        return rowsAffected == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    internal static async Task<Results<Ok<ResultSet<ActivityLogEntry>>, ValidationProblem>> GetMyActivityLogs(
        ClaimsPrincipal currentUser,
        IActivityLogStore activityLogStore,
        [AsParameters] ListOptions options,
        [AsParameters] ActivityLogEntryFilterBase filter
    ) {
        if (currentUser == null || string.IsNullOrWhiteSpace(currentUser.FindSubjectId())) {
            return TypedResults.ValidationProblem(ValidationErrors.AddError("subject", "The current user is not authenticated."));
        }
        if (options.Size > 100) {
            return TypedResults.ValidationProblem(ValidationErrors.AddError("size", "Max allowed value for page size is 100."));
        }
        var activityLogs = await activityLogStore.ListAsync(options, new ActivityLogEntryFilter {
            From = filter.From,
            To = filter.To,
            ApplicationId = filter.ApplicationId,
            Severity = filter.Severity,
            Subject = currentUser.FindSubjectId()
        });
        return TypedResults.Ok(activityLogs);
    }
}
