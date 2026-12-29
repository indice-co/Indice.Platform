using System.Security.Claims;
using Indice.Features.Cases.Core;
using Indice.Features.Cases.Core.Models;
using Indice.Features.Cases.Core.Services.Abstractions;
using Indice.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Cases.Server.Authorization;

/// <summary>This authorization requirement specifies that an endpoint must be accessible only to Admins, Users with admin role and user that can view a case based on Access Rules.</summary>
public class CasesAccessMemberHandler : AuthorizationHandler<CasesRecordsAccessLevelRequirement>, IAuthorizationRequirement
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<CasesAccessMemberHandler> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly CasesOptions _casesOptions;
    private readonly ICaseAuthorizationProvider _memberAuthorizationProvider;

    /// <summary>
    /// Creates a new instance of <see cref="CasesAccessOwnerHandler"/>.
    /// </summary>
    /// <param name="cache"></param>
    /// <param name="casesOptions"></param>
    /// <param name="logger"></param>
    /// <param name="httpContextAccessor"></param>
    /// <param name="memberAuthorizationProvider"></param>
    /// <exception cref="ArgumentNullException"></exception>
    public CasesAccessMemberHandler(
        IDistributedCache cache,
        IOptions<CasesOptions> casesOptions,
        ILogger<CasesAccessMemberHandler> logger,
        IHttpContextAccessor httpContextAccessor,
        ICaseAuthorizationProvider memberAuthorizationProvider) {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _casesOptions = casesOptions?.Value ?? throw new ArgumentNullException(nameof(casesOptions));
        _memberAuthorizationProvider = memberAuthorizationProvider;
    }

    /// <summary>Creates a new instance of <see cref="CasesAccessRoleBasedHandler"/>.</summary>
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CasesRecordsAccessLevelRequirement requirement) {
        var userIsAnonymous = context.User?.Identity == null || !context.User.Identities.Any(identity => identity.IsAuthenticated);
        if (userIsAnonymous) {
            _logger.LogInformation("Request is unauthorized.");
            return;
        }

        var allowedUser = !string.IsNullOrEmpty(context.User!.FindSubjectId()) &&
            (context.User!.IsAdmin() || context.User!.HasRoleClaim(BasicRoleNames.CasesAdministrator));

        // A principal without a subject is only trusted when it is an explicitly flagged system client (e.g. client credentials of a backend worker).
        var allowedClient = string.IsNullOrEmpty(context.User!.FindSubjectId()) && context.User!.IsSystemClient();
        if (string.IsNullOrEmpty(context.User!.FindSubjectId()) && !allowedClient) {
            return;
        }

        if (allowedUser || allowedClient) {
            context.Succeed(requirement);
            return;
        }

        // Membership is resolved from access rules that only apply to users, so do not look it up for any other subjectless client.
        if (string.IsNullOrEmpty(context.User!.FindSubjectId())) {
            _logger.LogInformation("Request has no subject and is not from a system client.");
            return;
        }

        var actor = context.User!.UserToActor(_casesOptions);
        var routeData = _httpContextAccessor.HttpContext!.GetRouteData();
        if (!Guid.TryParse((string?)routeData.Values["caseId"], out var caseId)) {
            // If you cannot determine if requirement succeeded or not, please do nothing.
            caseId = Guid.Empty;
        }

        var isMember = await CheckMembershipAsync(actor, caseId, requirement);
        if (!isMember) {
            _logger.LogInformation("User {UserId} is not a member.", actor.Id);

        } else {
            context.Succeed(requirement);
        }
    }

    private async Task<bool> CheckMembershipAsync(UserActor actor, Guid caseId, CasesRecordsAccessLevelRequirement requirement) {

        var cacheKey = $"member:{actor.Id}-caseId:{caseId}-level:{requirement.MinimumAccessLevel}";
        var value = await _cache.GetStringAsync(cacheKey);
        var entryExists = value != null;
        if (entryExists && int.TryParse(value, out var accessLevel)) {

            return accessLevel >= (int)requirement.MinimumAccessLevel;
        }
        accessLevel = await _memberAuthorizationProvider.MemberAccess(actor, caseId);
        // Add to cache. 
        var cacheEntryOptions = new DistributedCacheEntryOptions().SetSlidingExpiration(TimeSpan.FromMinutes(5));
        await _cache.SetStringAsync(cacheKey, $"{accessLevel}", cacheEntryOptions);
        return accessLevel >= (int)requirement.MinimumAccessLevel;
    }
}