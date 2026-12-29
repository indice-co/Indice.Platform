using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using FluentValidation;
using Indice.Events;
using Indice.Features.Cases.Core;
using Indice.Features.Cases.Core.Data;
using Indice.Features.Cases.Core.Data.Models;
using Indice.Features.Cases.Core.Events;
using Indice.Features.Cases.Core.Localization;
using Indice.Features.Cases.Core.Models;
using Indice.Features.Cases.Core.Services;
using Indice.Features.Cases.Core.Services.Abstractions;
using Indice.Features.Cases.Core.Services.CaseMessageService;
using Indice.Features.Cases.Server;
using Indice.Features.Cases.Server.Authorization;
using Indice.Features.Cases.Server.Endpoints.Validators;
using Indice.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Indice.Features.Cases.Tests;

/// <summary>
/// Subscriptions to the new comments of a case, from the endpoints to the handler of the integrator.
/// Runs on SQL Server (LocalDB): the changes are ExecuteUpdate and ExecuteDelete, which the in-memory provider does not support.
/// </summary>
public class CaseSubscriptionTests : IAsyncLifetime
{
    private const string Owner = "owner";
    private const string CoOwner = "co-owner";
    private const string Officer = "officer";
    private const string SecondOfficer = "second-officer";
    private const string Administrator = "administrator";
    private const string Stranger = "stranger";
    private readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly string _connectionString = $"Server=(localdb)\\MSSQLLocalDB;Database=Indice.Features.Cases.Subscriptions_{Guid.NewGuid()};Trusted_Connection=True;MultipleActiveResultSets=true";

    private readonly Guid _caseTypeId = Guid.NewGuid();
    private readonly Guid _caseId = Guid.NewGuid();
    private readonly Guid _managedCaseId = Guid.NewGuid();
    private readonly List<CaseCommentNotificationEvent> _notifications = [];
    private readonly RivalSave _rival = new();
    private IHost _host = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync() {
        await using (var db = CreateContext()) {
            await db.Database.EnsureCreatedWithRetryAsync(TestContext.Current.CancellationToken);
            await Seed(db);
        }
        _host = await CreateHost();
        _client = _host.GetTestClient();
    }

    public async ValueTask DisposeAsync() {
        _client?.Dispose();
        _host?.Dispose();
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Public_comment_notifies_every_subscriber_except_its_author() {
        await SubscribeEveryone();

        await OfficerComments(isPrivate: false);
        await CustomerComments(Owner);
        await CustomerComments(CoOwner);

        Assert.Collection(_notifications,
            x => AssertSubscribers(x, customers: [CoOwner, Owner], officers: [SecondOfficer]),
            x => AssertSubscribers(x, customers: [CoOwner], officers: [Officer, SecondOfficer]),
            x => AssertSubscribers(x, customers: [Owner], officers: [Officer, SecondOfficer]));
    }

    [Fact]
    public async Task Private_comment_never_notifies_a_customer() {
        await SubscribeEveryone();

        await OfficerComments(isPrivate: true);

        AssertSubscribers(Assert.Single(_notifications), customers: [], officers: [SecondOfficer]);
    }

    [Fact]
    public async Task Upload_notifies_like_any_other_comment() {
        await SubscribeEveryone();

        using var scope = _host.Services.CreateScope();
        var attachmentId = await scope.ServiceProvider.GetRequiredService<IMyCaseMessageService>().Send(_caseId, Actor(Owner), new Message {
            FileName = "document.txt",
            FileStreamAccessor = () => new MemoryStream(Encoding.UTF8.GetBytes("case document"))
        });

        var notification = Assert.Single(_notifications);
        Assert.Equal(attachmentId, notification.Comment.AttachmentId);
        AssertSubscribers(notification, customers: [CoOwner], officers: [Officer, SecondOfficer]);
    }

    [Fact]
    public async Task Event_carries_the_comment_the_reference_number_and_the_subscribers() {
        await Put(Owner, "my", isMuted: false);

        await OfficerComments(isPrivate: false);

        var notification = Assert.Single(_notifications);
        Assert.Equal("REF-1", notification.ReferenceNumber);
        Assert.Equal((_caseId, "Hello", Officer), (notification.Comment.CaseId, notification.Comment.Text, notification.Comment.CreatedBy.Id));
        var subscriber = Assert.Single(notification.Subscribers);
        Assert.Equal((Owner, "owner Tester", "owner@example.test", true), (subscriber.UserId, subscriber.Name, subscriber.Email, subscriber.IsCustomer));
    }

    [Fact]
    public async Task Nothing_is_published_without_someone_to_notify() {
        // nobody is subscribed, although the case has an owner, a co-owner and an assignee
        await OfficerComments(isPrivate: false);
        await CustomerComments(Owner);

        // only the author is subscribed
        await Put(Owner, "my", isMuted: false);
        await CustomerComments(Owner);

        // only a customer is subscribed and the comment is private
        await OfficerComments(isPrivate: true);

        // the only other subscriber is muted
        await Put(Owner, "my", isMuted: true);
        await OfficerComments(isPrivate: false);

        Assert.Empty(_notifications);
    }

    [Fact]
    public void Nothing_is_registered_unless_the_host_asks_for_it() {
        var byDefault = new ServiceCollection().AddCasesCore();
        var optedIn = new ServiceCollection().AddCasesCore(options => options.UseCommentNotifications<RecordingHandler>());

        Assert.DoesNotContain(byDefault, x => x.ServiceType == typeof(IPlatformEventHandler<CaseCommentAddedEvent>));
        Assert.Single(optedIn, x => x.ServiceType == typeof(IPlatformEventHandler<CaseCommentAddedEvent>));
        Assert.Single(optedIn, x => x.ServiceType == typeof(IPlatformEventHandler<CaseCommentNotificationEvent>) && x.ImplementationType == typeof(RecordingHandler));
    }

    [Theory]
    [InlineData("my", CoOwner, true)] // a co-owner that can only read
    [InlineData("manage", Officer, false)]
    public async Task Subscribe_mute_and_unmute_keep_one_row(string api, string user, bool isCustomer) {
        Assert.Equal((false, false), await Get(user, api));
        // there is nothing to mute yet, and muting does not subscribe
        Assert.Equal(HttpStatusCode.NoContent, await Put(user, api, isMuted: true));
        Assert.Equal((false, false), await Get(user, api));
        Assert.Empty(await Subscriptions());

        Assert.Equal(HttpStatusCode.NoContent, await Put(user, api, isMuted: false));
        Assert.Equal((true, false), await Get(user, api));
        var created = Assert.Single(await Subscriptions());
        Assert.Equal((user, isCustomer, $"{user} Tester", $"{user}@example.test"), (created.UserId, created.IsCustomer, created.Name, created.Email));

        Assert.Equal(HttpStatusCode.NoContent, await Put(user, api, isMuted: true));
        Assert.Equal((true, true), await Get(user, api));
        var muted = Assert.Single(await Subscriptions());
        Assert.True(muted.UpdatedAt > created.UpdatedAt);
        Assert.Equal(created.UpdatedAt, created.CreatedAt);
        Assert.Equal(created.CreatedAt, muted.CreatedAt);

        // unmuting refreshes the email, and an email is not required
        Assert.Equal(HttpStatusCode.NoContent, await Put(user, api, isMuted: false, email: "new@example.test"));
        Assert.Equal((true, false), await Get(user, api));
        Assert.Equal("new@example.test", Assert.Single(await Subscriptions()).Email);
        Assert.Equal(HttpStatusCode.NoContent, await Put(user, api, isMuted: false, email: ""));
        Assert.Null(Assert.Single(await Subscriptions()).Email);
    }

    [Fact]
    public async Task User_without_an_email_can_subscribe() {
        Assert.Equal(HttpStatusCode.NoContent, await Put(Owner, "my", isMuted: false, email: ""));

        Assert.Null(Assert.Single(await Subscriptions()).Email);
    }

    [Fact]
    public async Task Subscribing_needs_access_to_the_case_and_a_user() {
        Assert.Equal(HttpStatusCode.Forbidden, await Put(Stranger, "my", isMuted: false));
        Assert.Equal(HttpStatusCode.Forbidden, await Put(Stranger, "my", isMuted: false, caseId: Guid.NewGuid()));
        // a back-officer needs access to this case, the role is not enough
        Assert.Equal(HttpStatusCode.Forbidden, await Put(Stranger, "manage", isMuted: false));
        // customers cannot open the cases of the Managed channel, not even their own
        Assert.Equal(HttpStatusCode.Forbidden, await Put(Owner, "my", isMuted: false, caseId: _managedCaseId));
        // an administrator passes the authorization for any id
        Assert.Equal(HttpStatusCode.NotFound, await Put(Administrator, "manage", isMuted: false, caseId: Guid.NewGuid(), role: BasicRoleNames.CasesAdministrator));
        // a system client opens every case, but it is nobody to notify
        Assert.Equal(HttpStatusCode.Forbidden, await Put("", "manage", isMuted: false));
        // a request that does not say what it wants subscribes nobody
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(Owner, HttpMethod.Put, $"/my/cases/{_caseId}/subscription", new { })).StatusCode);

        Assert.Empty(await Subscriptions());
    }

    [Fact]
    public async Task Back_officer_that_lost_access_cannot_subscribe_while_the_authorization_still_remembers_them() {
        // the authorization keeps this answer for some minutes
        Assert.Equal(HttpStatusCode.NoContent, await Put(Officer, "manage", isMuted: true));
        // without a matching access rule, the real provider throws
        _host.Services.GetRequiredService<ICaseAuthorizationProvider>()
            .MemberAccess(Arg.Is<UserActor>(x => x.Id == Officer), Arg.Any<Guid>())
            .Returns(Task.FromException<int>(new InvalidOperationException("Sequence contains no elements.")));

        Assert.Equal(HttpStatusCode.NotFound, await Put(Officer, "manage", isMuted: false));

        Assert.Empty(await Subscriptions());
    }

    [Fact]
    public async Task Subscribing_that_loses_to_a_simultaneous_one_still_succeeds() {
        _rival.BeforeSave = async () => {
            await using var other = CreateContext();
            other.CaseSubscriptions.Add(Subscription(Owner, isCustomer: true));
            await other.SaveChangesAsync();
        };

        Assert.Equal(HttpStatusCode.NoContent, await Put(Owner, "my", isMuted: false));

        Assert.Single(await Subscriptions());
    }

    [Fact]
    public async Task Removing_a_co_owner_mutes_their_subscription_and_nobody_elses() {
        await SubscribeEveryone();
        await using (var db = CreateContext()) {
            // the same person also follows another case
            db.CaseSubscriptions.Add(Subscription(CoOwner, isCustomer: true, _managedCaseId));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(HttpStatusCode.NoContent, await RemoveCoOwner(CoOwner));

        var muted = Assert.Single(await Subscriptions(), x => x.IsMuted);
        Assert.Equal((_caseId, CoOwner, true), (muted.CaseId, muted.UserId, muted.IsCustomer));
        Assert.Equal($"{CoOwner}@example.test", muted.Email);

        // the owner is not a co-owner: nothing happens to them
        Assert.Equal(HttpStatusCode.NotFound, await RemoveCoOwner(Owner));
        Assert.Single(await Subscriptions(), x => x.IsMuted);

        // added back they stay muted, until they unmute it themselves
        Assert.Equal(HttpStatusCode.NoContent, (await Send(Administrator, HttpMethod.Post, $"/manage/cases/{_caseId}/co-owners",
            new { coOwner = new { userId = CoOwner }, permission = "Reader" }, BasicRoleNames.CasesAdministrator)).StatusCode);
        Assert.Equal((true, true), await Get(CoOwner, "my"));
        Assert.Equal(HttpStatusCode.NoContent, await Put(CoOwner, "my", isMuted: false));
        Assert.Equal((true, false), await Get(CoOwner, "my"));
    }

    [Fact]
    public async Task Person_on_both_sides_of_a_case_has_one_subscription_of_the_side_they_last_used() {
        Assert.Equal(HttpStatusCode.NoContent, (await Send(Administrator, HttpMethod.Post, $"/manage/cases/{_caseId}/co-owners",
            new { coOwner = new { userId = Officer }, permission = "Reader" }, BasicRoleNames.CasesAdministrator)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, await Put(Officer, "my", isMuted: false));
        Assert.True(Assert.Single(await Subscriptions()).IsCustomer);
        // the back-office shows the same subscription
        Assert.Equal((true, false), await Get(Officer, "manage"));

        Assert.Equal(HttpStatusCode.NoContent, await Put(Officer, "manage", isMuted: false));
        Assert.False(Assert.Single(await Subscriptions()).IsCustomer);

        // they still follow the case as a back-officer
        Assert.Equal(HttpStatusCode.NoContent, await RemoveCoOwner(Officer));
        Assert.False(Assert.Single(await Subscriptions()).IsMuted);
    }

    [Fact]
    public async Task Removing_a_co_owner_that_muted_the_case_keeps_when_they_muted_it() {
        await Put(CoOwner, "my", isMuted: false);
        await Put(CoOwner, "my", isMuted: true);
        var mutedAt = Assert.Single(await Subscriptions()).UpdatedAt;

        Assert.Equal(HttpStatusCode.NoContent, await RemoveCoOwner(CoOwner));

        Assert.Equal(mutedAt, Assert.Single(await Subscriptions()).UpdatedAt);
    }

    [Fact]
    public async Task Removed_co_owner_cannot_subscribe_while_their_access_is_still_cached() {
        Assert.Equal((false, false), await Get(CoOwner, "my"));
        await using (var db = CreateContext()) {
            // removed behind the back of the cache, the way another instance of the host would
            await db.CaseCoOwners.Where(x => x.UserId == CoOwner).ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(HttpStatusCode.NotFound, await Put(CoOwner, "my", isMuted: false));

        Assert.Empty(await Subscriptions());
    }

    [Fact]
    public async Task Creating_a_case_subscribes_the_creator_only_when_asked() {
        var request = new { caseTypeCode = "T" };
        var subscribe = new { caseTypeCode = "T", subscribe = true };

        Assert.Equal(HttpStatusCode.OK, (await Send(Owner, HttpMethod.Post, "/my/cases", request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(Officer, HttpMethod.Post, "/manage/cases", request, BasicRoleNames.CasesUser)).StatusCode);
        // a system client creates cases, as before
        Assert.Equal(HttpStatusCode.OK, (await Send("", HttpMethod.Post, "/manage/cases", request)).StatusCode);
        Assert.Empty(await Subscriptions());

        var customerCaseId = await CreatedId(await Send(Owner, HttpMethod.Post, "/my/cases", subscribe));
        var officerCaseId = await CreatedId(await Send(Officer, HttpMethod.Post, "/manage/cases", subscribe, BasicRoleNames.CasesUser));

        var subscriptions = await Subscriptions();
        Assert.Equal(2, subscriptions.Count);
        Assert.Single(subscriptions, x => x.CaseId == customerCaseId && x.UserId == Owner && x.IsCustomer && !x.IsMuted && x.Email == "owner@example.test");
        Assert.Single(subscriptions, x => x.CaseId == officerCaseId && x.UserId == Officer && !x.IsCustomer && !x.IsMuted);
    }

    [Fact]
    public async Task Creating_a_case_cannot_subscribe_a_system_client() {
        var subscribe = new { caseTypeCode = "T", subscribe = true };
        await using var db = CreateContext();
        var before = await db.Cases.CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await Send("", HttpMethod.Post, "/manage/cases", subscribe)).StatusCode);

        Assert.Equal(before, await db.Cases.CountAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await Subscriptions());
    }

    [Fact]
    public async Task A_client_without_a_subject_that_is_not_a_system_client_cannot_manage_cases() {
        // without a matching access rule, the real provider throws, so the membership lookup must not be reached
        _host.Services.GetRequiredService<ICaseAuthorizationProvider>()
            .MemberAccess(Arg.Any<UserActor>(), Arg.Any<Guid>())
            .Returns(Task.FromException<int>(new InvalidOperationException("Sequence contains no elements.")));
        await using var db = CreateContext();
        var before = await db.Cases.CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsClient(HttpMethod.Get, $"/manage/cases/{_caseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsClient(HttpMethod.Get, $"/manage/cases/{_caseId}/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsClient(HttpMethod.Get, "/manage/cases")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsClient(HttpMethod.Post, "/manage/cases", new { caseTypeCode = "T", owner = new { userId = Owner } })).StatusCode);

        Assert.Equal(before, await db.Cases.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Deleting_a_case_deletes_its_subscriptions() {
        await SubscribeEveryone();
        await using var db = CreateContext();
        await db.Cases.Where(x => x.Id == _caseId).ExecuteUpdateAsync(x => x.SetProperty(c => c.Draft, true), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(Owner, HttpMethod.Delete, $"/my/cases/{_caseId}")).StatusCode);

        Assert.Empty(await Subscriptions());
    }

    private async Task SubscribeEveryone() {
        Assert.Equal(HttpStatusCode.NoContent, await Put(Owner, "my", isMuted: false));
        Assert.Equal(HttpStatusCode.NoContent, await Put(CoOwner, "my", isMuted: false));
        Assert.Equal(HttpStatusCode.NoContent, await Put(Officer, "manage", isMuted: false));
        Assert.Equal(HttpStatusCode.NoContent, await Put(SecondOfficer, "manage", isMuted: false));
    }

    private async Task OfficerComments(bool isPrivate) {
        using var scope = _host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAdminCaseMessageService>().Send(_caseId, Actor(Officer), new Message { Comment = "Hello", PrivateComment = isPrivate });
    }

    private async Task CustomerComments(string user) {
        // a co-owner needs more than the reader permission to comment, but not to hear about comments
        await using (var db = CreateContext()) {
            await db.CaseCoOwners.ExecuteUpdateAsync(x => x.SetProperty(c => c.Permission, ContactPermission.Contributor), TestContext.Current.CancellationToken);
        }
        using var scope = _host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IMyCaseMessageService>().Send(_caseId, Actor(user), new Message { Comment = "Any news?" });
    }

    private void AssertSubscribers(CaseCommentNotificationEvent notification, string[] customers, string[] officers) {
        Assert.Equal(customers, notification.Subscribers.Where(x => x.IsCustomer).Select(x => x.UserId).Order());
        Assert.Equal(officers, notification.Subscribers.Where(x => !x.IsCustomer).Select(x => x.UserId).Order());
    }

    private async Task<List<DbCaseSubscription>> Subscriptions() {
        await using var db = CreateContext();
        return await db.CaseSubscriptions.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(bool IsSubscribed, bool IsMuted)> Get(string user, string api) {
        var response = await Send(user, HttpMethod.Get, $"/{api}/cases/{_caseId}/subscription", role: api == "manage" ? BasicRoleNames.CasesUser : null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return (body.GetProperty("isSubscribed").GetBoolean(), body.GetProperty("isMuted").GetBoolean());
    }

    private async Task<HttpStatusCode> Put(string user, string api, bool isMuted, Guid? caseId = null, string? email = null, string? role = null) =>
        (await Send(user, HttpMethod.Put, $"/{api}/cases/{caseId ?? _caseId}/subscription", new { isMuted }, role ?? (api == "manage" ? BasicRoleNames.CasesUser : null), email)).StatusCode;

    private async Task<HttpStatusCode> RemoveCoOwner(string user) =>
        (await Send(Administrator, HttpMethod.Delete, $"/manage/cases/{_caseId}/co-owners/{user}", role: BasicRoleNames.CasesAdministrator)).StatusCode;

    private async Task<Guid> CreatedId(HttpResponseMessage response) {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetGuid();
    }

    /// <summary>Sends a request as the user, or as a system client when the user is empty.</summary>
    private async Task<HttpResponseMessage> Send(string user, HttpMethod method, string url, object? body = null, string? role = null, string? email = null) {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Test-User", user);
        request.Headers.Add("X-Test-Email", email ?? $"{user}@example.test");
        if (role is not null) {
            request.Headers.Add("X-Test-Role", role);
        }
        if (body is not null) {
            request.Content = JsonContent.Create(body, options: Json);
        }
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends a request as a client credentials token without a subject that is not flagged as a system client.</summary>
    private async Task<HttpResponseMessage> SendAsClient(HttpMethod method, string url, object? body = null) {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Test-User", string.Empty);
        request.Headers.Add("X-Test-Non-System-Client", "true");
        if (body is not null) {
            request.Content = JsonContent.Create(body, options: Json);
        }
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private CasesDbContext CreateContext() => new(new DbContextOptionsBuilder<CasesDbContext>().UseSqlServer(_connectionString).Options);

    private UserActor Actor(string id) => new() { Id = id, Name = id, Email = $"{id}@example.test" };

    private AuditMeta Audit(string id) => new() { Id = id, Name = id, Email = $"{id}@example.test", When = DateTimeOffset.UtcNow };

    private DbCaseSubscription Subscription(string user, bool isCustomer, Guid? caseId = null) => new() {
        CaseId = caseId ?? _caseId, UserId = user, IsCustomer = isCustomer, Name = user, Email = $"{user}@example.test",
        CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    /// <summary>A submitted case and one of the Managed channel, of the same owner.</summary>
    private async Task Seed(CasesDbContext db) {
        var caseType = new DbCaseType { Id = _caseTypeId, Code = "T", Title = "Test", DataSchema = "{}" };
        var submitted = new DbCheckpointType { Id = Guid.NewGuid(), CaseTypeId = caseType.Id, Code = "Submitted", Status = CaseStatus.Submitted };
        db.CaseTypes.Add(caseType);
        db.CheckpointTypes.Add(submitted);
        (Guid Id, string Channel)[] rows = [(_caseId, CasesCoreConstants.Channels.External), (_managedCaseId, CasesCoreConstants.Channels.Managed)];
        var cases = rows.Select(x => new DbCase {
            Id = x.Id, CaseTypeId = caseType.Id, Channel = x.Channel, ReferenceNumber = "REF-1", CreatedBy = Audit(Owner), AssignedTo = Audit(Officer),
            Owner = new ContactMeta { UserId = Owner, FirstName = "Olivia", LastName = "Owner" }
        }).ToList();
        db.Cases.AddRange(cases);
        db.CaseCoOwners.Add(new DbCaseCoOwner { CaseId = _caseId, UserId = CoOwner, Permission = ContactPermission.Reader, AddedBy = Audit(Administrator) });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        // The case and its checkpoint point at each other, so they are linked in a second step.
        foreach (var @case in cases) {
            var checkpoint = new DbCheckpoint { Id = Guid.NewGuid(), CaseId = @case.Id, CheckpointTypeId = submitted.Id, CreatedBy = Audit(Owner) };
            db.Checkpoints.Add(checkpoint);
            @case.CheckpointId = checkpoint.Id;
            @case.PublicCheckpointId = checkpoint.Id;
        }
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The real services, events and registration. The execution strategy retries, as on a host that talks to Azure SQL.</summary>
    private async Task<IHost> CreateHost() =>
        await new HostBuilder().ConfigureWebHost(builder => {
            builder.UseTestServer();
            builder.ConfigureServices(services => {
                services.AddRouting();
                services.AddLogging();
                services.AddHttpContextAccessor();
                services.AddDistributedMemoryCache();
                services.AddLimitUpload();
                services.AddEndpointParameterFluentValidation();
                services.AddValidatorsFromAssemblyContaining<UpdateCaseSubscriptionRequestValidator>();
                services.Configure<CaseServerOptions>(_ => { });
                services.Configure<CasesOptions>(options => options.ReferenceNumberEnabled = false);
                services.AddDbContext<CasesDbContext>(options => options.UseSqlServer(_connectionString, x => x.EnableRetryOnFailure()).AddInterceptors(_rival));
                services.AddAuthentication("Bearer").AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Bearer", _ => { });
                services.AddAuthorization();
                services.AddTransient<IAuthorizationHandler, CasesAccessOwnerHandler>();
                services.AddTransient<IAuthorizationHandler, CasesAccessRoleBasedHandler>();
                services.AddTransient<IAuthorizationHandler, CasesAccessMemberHandler>();
                // the two back-officers can read the cases, and nobody else of the back-office can
                var accessProvider = Substitute.For<ICaseAuthorizationProvider>();
                accessProvider.MemberAccess(Arg.Any<UserActor>(), Arg.Any<Guid>()).Returns(-1);
                accessProvider.MemberAccess(Arg.Is<UserActor>(x => x.Id == Officer || x.Id == SecondOfficer), Arg.Any<Guid>()).Returns((int)CasesAccessLevel.Read);
                services.AddSingleton(accessProvider);
                services.AddDefaultPlatformEventService();
                services.AddCaseEventHandler<CaseCoOwnerAddedEvent, CasesAccessOwnerCacheInvalidationHandler>();
                services.AddCaseEventHandler<CaseCoOwnerRemovedEvent, CasesAccessOwnerCacheInvalidationHandler>();
                services.AddSingleton(_notifications);
                new CasesOptions(services).UseCommentNotifications<RecordingHandler>();
                services.AddTransient<IMyCaseService, MyCaseService>();
                services.AddTransient<IMyCaseMessageService, MyCaseMessageService>();
                services.AddTransient<IAdminCaseService, AdminCaseService>();
                services.AddTransient<IAdminCaseMessageService, AdminCaseMessageService>();
                services.AddSingleton(new CaseSharedResourceService(Substitute.For<IStringLocalizerFactory>()));
                services.AddSingleton(Substitute.For<ISchemaValidator>());
                services.AddSingleton(Substitute.For<ICaseAttachmentScanService>());
                services.AddSingleton(Substitute.For<IJsonTranslationService>());
                services.AddSingleton(Substitute.For<ICaseTemplateService>());
                services.AddSingleton(Substitute.For<ICasePdfService>());
                services.AddSingleton(Substitute.For<ICasesWorkflowManager>());
                services.AddSingleton(Substitute.For<ICaseActionsService>());
                services.AddSingleton(Substitute.For<ICaseApprovalService>());
                services.AddSingleton(Substitute.For<ICaseDataInitializer>());
            });
            builder.Configure(app => {
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints => {
                    endpoints.MapMyCases();
                    endpoints.MapAdminCases();
                });
            });
        }).StartAsync(TestContext.Current.CancellationToken);

    /// <summary>Stands for the handler of the integrator and keeps what it receives.</summary>
    private sealed class RecordingHandler(List<CaseCommentNotificationEvent> received) : IPlatformEventHandler<CaseCommentNotificationEvent>
    {
        public Task Handle(CaseCommentNotificationEvent @event, PlatformEventArgs args) {
            received.Add(@event);
            return Task.CompletedTask;
        }
    }

    /// <summary>Runs <see cref="BeforeSave"/> once, right before the next save, the way a request that got there first would.</summary>
    private sealed class RivalSave : SaveChangesInterceptor
    {
        public Func<Task>? BeforeSave { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) {
            var beforeSave = BeforeSave;
            BeforeSave = null;
            if (beforeSave is not null) {
                await beforeSave();
            }
            return result;
        }
    }

    private sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() {
            var user = Request.Headers["X-Test-User"].ToString();
            var claims = new List<Claim> { new(BasicClaimTypes.Scope, CasesCoreConstants.DefaultScopeName) };
            if (string.IsNullOrEmpty(user)) {
                claims.Add(new(BasicClaimTypes.ClientId, "worker"));
                if (string.IsNullOrEmpty(Request.Headers["X-Test-Non-System-Client"].ToString())) {
                    claims.Add(new($"client_{BasicClaimTypes.System}", "true"));
                }
            } else {
                claims.Add(new(BasicClaimTypes.Subject, user));
                claims.Add(new(BasicClaimTypes.GivenName, user));
                claims.Add(new(BasicClaimTypes.FamilyName, "Tester"));
                var email = Request.Headers["X-Test-Email"].ToString();
                if (!string.IsNullOrEmpty(email)) {
                    claims.Add(new(BasicClaimTypes.Email, email));
                }
                var role = Request.Headers["X-Test-Role"].ToString();
                if (!string.IsNullOrEmpty(role)) {
                    claims.Add(new(BasicClaimTypes.Role, role));
                }
            }
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
