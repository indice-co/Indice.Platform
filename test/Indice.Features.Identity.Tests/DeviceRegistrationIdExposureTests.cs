using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Indice.AspNetCore.Authorization;
using Indice.Features.Identity.Core;
using Indice.Features.Identity.Core.Data;
using Indice.Features.Identity.Core.Data.Models;
using Indice.Features.Identity.Core.Data.Stores;
using Indice.Features.Identity.Server;
using Indice.Features.Identity.SignInLogs;
using Indice.Features.Identity.SignInLogs.Abstractions;
using Indice.Features.Identity.SignInLogs.Models;
using Indice.Security;
using Indice.Types;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Indice.Features.Identity.Tests;

/// <summary>The registration id of a user device identifies the device in the 'device_authentication' grant. These tests check that an access token of the user cannot read it back from the identity API.</summary>
public class DeviceRegistrationIdExposureTests : IAsyncLifetime
{
    private const string DeviceId = "a-device-chosen-by-the-app";
    private const string DeviceName = "Test phone";
    private readonly Guid _registrationId = Guid.NewGuid();
    private readonly string _userId = Guid.NewGuid().ToString();
    private IHost _host = null!;
    private HttpClient _httpClient = null!;
    private ClaimsPrincipal _currentPrincipal = null!;

    public async ValueTask InitializeAsync() {
        var databaseName = $"DeviceRegistrationIdExposureTests_{Guid.NewGuid()}";
        _host = new HostBuilder().ConfigureWebHost(builder => {
            builder.UseTestServer();
            builder.ConfigureServices((context, services) => {
                services.AddDbContext<ExtendedIdentityDbContext<User, Role>>(dbBuilder => dbBuilder.UseInMemoryDatabase(databaseName));
                services.AddTransient(serviceProvider => new ExtendedIdentityDbContextSeedOptions<User, Role> { InitialUsers = [], CustomRoles = [] });
                services.AddDataProtection();
                services.AddHttpContextAccessor();
                services.AddTransient<IUserRequirementProvider<User>, UserRequirementProviderNoOp>();
                services.AddIdentity<User, Role>()
                        .AddExtendedUserManager()
                        .AddUserStore<ExtendedUserStore<ExtendedIdentityDbContext<User, Role>, User, Role>>()
                        .AddExtendedSignInManager()
                        .AddEntityFrameworkStores<ExtendedIdentityDbContext<User, Role>>()
                        .AddDefaultTokenProviders()
                        .AddExtendedPhoneNumberTokenProvider(context.Configuration)
                        .AddIdentityMessageDescriber();
                services.AddIdentityServer()
                        .AddInMemoryIdentityResources([])
                        .AddInMemoryApiScopes([])
                        .AddInMemoryApiResources([])
                        .AddInMemoryClients([])
                        .AddAspNetIdentity<User>()
                        .AddInMemoryPersistedGrants()
                        .AddSignInLogs(options => {
                            options.UseEntityFrameworkCoreStore(dbBuilder => dbBuilder.UseInMemoryDatabase($"{databaseName}_SignInLogs"));
                            options.Enable = true;
                            options.Cleanup.Enable = false;
                        });
                services.AddPushNotificationServiceNoop();
                services.AddDefaultPlatformEventService();
                services.AddEndpointParameterFluentValidation();
                services.AddOutputCache();
                services.AddLogging();
                services.AddLocalization()
                        .AddActionRateLimiter(context.Configuration)
                        .AddRouting()
                        .AddAuthorization(authOptions => authOptions.AddPolicy(IdentityEndpoints.Policies.BeLogsReader, policy => policy
                            .AddAuthenticationSchemes(IdentityEndpoints.AuthenticationScheme)
                            .RequireAuthenticatedUser()
                            .RequireRole(BasicRoleNames.Administrator)))
                        .AddAuthentication(MockAuthenticationDefaults.AuthenticationScheme)
                        .AddJwtBearer(options => options.ForwardDefaultSelector = httpContext => MockAuthenticationDefaults.AuthenticationScheme)
                        .AddMock(IdentityEndpoints.AuthenticationScheme, "LocalApi", () => _currentPrincipal);
            });
            builder.Configure(app => {
                app.UseAuthentication();
                app.UseRouting();
                app.UseAuthorization();
                app.UseOutputCache();
                app.UseEndpoints(routes => {
                    new IdentityServerEndpointRouteBuilder(routes).MapMyDevices();
                    routes.MapSignInLogs();
                });
            });
        }).Start();
        _httpClient = new HttpClient(_host.GetTestServer().CreateHandler()) {
            BaseAddress = new Uri("https://server")
        };
        using var scope = _host.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<ExtendedUserManager<User>>();
        var user = new User("device.owner@indice.gr", _userId) { Email = "device.owner@indice.gr", EmailConfirmed = true };
        Assert.True((await userManager.CreateAsync(user)).Succeeded);
        var dbContext = scope.ServiceProvider.GetRequiredService<ExtendedIdentityDbContext<User, Role>>();
        dbContext.UserDevices.Add(new UserDevice(_registrationId) {
            UserId = _userId,
            DeviceId = DeviceId,
            Name = DeviceName,
            Platform = DevicePlatform.Android,
            ClientType = DeviceClientType.Native,
            DateCreated = DateTimeOffset.UtcNow
        });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var signInLogStore = scope.ServiceProvider.GetRequiredService<ISignInLogStore>();
        // A device login. The enrichers store the registration id of the device in the extra data of the entry.
        await signInLogStore.CreateAsync(new SignInLogEntry {
            ActionName = "Token Issued Success",
            ApplicationId = "mobile-app",
            SubjectId = _userId,
            Succeeded = true,
            GrantType = CustomGrantTypes.DeviceAuthentication,
            DeviceId = DeviceId,
            ExtraData = new SignInLogEntryExtraData {
                OriginalEventType = "TokenIssuedSuccessEvent",
                UserDevice = new SignInLogEntryUserDevice {
                    Id = _registrationId,
                    Name = DeviceName,
                    Platform = DevicePlatform.Android
                }
            }
        }, TestContext.Current.CancellationToken);
        // A login that carries no device.
        await signInLogStore.CreateAsync(new SignInLogEntry {
            ActionName = "User Login Success",
            ApplicationId = "web-app",
            SubjectId = _userId,
            Succeeded = true
        }, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync() {
        _httpClient.Dispose();
        try {
            await _host.StopAsync();
        } finally {
            _host.Dispose();
        }
    }

    [Fact]
    public async Task My_Devices_Do_Not_Return_The_Registration_Id() {
        _currentPrincipal = DeviceOwner();
        var listJson = await _httpClient.GetStringAsync("/api/my/devices", TestContext.Current.CancellationToken);
        var singleJson = await _httpClient.GetStringAsync($"/api/my/devices/{DeviceId}", TestContext.Current.CancellationToken);
        using var list = JsonDocument.Parse(listJson);
        using var single = JsonDocument.Parse(singleJson);
        var device = Assert.Single(list.RootElement.GetProperty("items").EnumerateArray());
        // The device is still listed and can be addressed by the id that the application chose for it.
        Assert.Equal(DeviceId, device.GetProperty("deviceId").GetString());
        Assert.Equal(DeviceId, single.RootElement.GetProperty("deviceId").GetString());
        Assert.False(device.TryGetProperty("registrationId", out _));
        Assert.False(single.RootElement.TryGetProperty("registrationId", out _));
        AssertDoesNotContain(_registrationId, listJson);
        AssertDoesNotContain(_registrationId, singleJson);
    }

    [Fact]
    public async Task Creating_A_Device_Does_Not_Return_Its_Registration_Id() {
        _currentPrincipal = DeviceOwner();
        const string newDeviceId = "a-second-device";
        var response = await _httpClient.PostAsJsonAsync("/api/my/devices", new {
            deviceId = newDeviceId,
            name = "Second phone",
            platform = (int)DevicePlatform.Android
        }, TestContext.Current.CancellationToken);
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201 but got {(int)response.StatusCode}: {json}");
        using var scope = _host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ExtendedIdentityDbContext<User, Role>>();
        var newDevice = await dbContext.UserDevices.SingleAsync(x => x.DeviceId == newDeviceId, TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(newDeviceId, document.RootElement.GetProperty("deviceId").GetString());
        Assert.False(document.RootElement.TryGetProperty("registrationId", out _));
        AssertDoesNotContain(newDevice.Id, json);
    }

    [Fact]
    public async Task My_Sign_In_Logs_Mask_The_Registration_Id() {
        _currentPrincipal = DeviceOwner();
        var json = await _httpClient.GetStringAsync("/api/my/sign-in-logs", TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        var logEntries = document.RootElement.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, logEntries.Count);
        var deviceLogin = Assert.Single(logEntries, x => x.GetProperty("grantType").GetString() == CustomGrantTypes.DeviceAuthentication);
        var userDevice = deviceLogin.GetProperty("extraData").GetProperty("userDevice");
        Assert.Equal(Guid.Empty, userDevice.GetProperty("id").GetGuid());
        // The rest of the device stays readable.
        Assert.Equal(DeviceName, userDevice.GetProperty("name").GetString());
        Assert.Equal(DeviceId, deviceLogin.GetProperty("deviceId").GetString());
        AssertDoesNotContain(_registrationId, json);
    }

    [Fact]
    public async Task Sign_In_Logs_Keep_The_Registration_Id_For_Log_Readers() {
        _currentPrincipal = LogReader();
        var json = await _httpClient.GetStringAsync("/api/sign-in-logs", TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        var deviceLogin = Assert.Single(document.RootElement.GetProperty("items").EnumerateArray(), x => x.GetProperty("grantType").GetString() == CustomGrantTypes.DeviceAuthentication);
        Assert.Equal(_registrationId, deviceLogin.GetProperty("extraData").GetProperty("userDevice").GetProperty("id").GetGuid());
    }

    private static void AssertDoesNotContain(Guid registrationId, string json) {
        Assert.DoesNotContain(registrationId.ToString("D"), json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(registrationId.ToString("N"), json, StringComparison.OrdinalIgnoreCase);
    }

    private ClaimsPrincipal DeviceOwner() => new(new ClaimsIdentity([
        new Claim(BasicClaimTypes.Subject, _userId),
        new Claim(BasicClaimTypes.Scope, IdentityEndpoints.Scope),
        new Claim("client_id", "mobile-app")
    ], "Dummy", "name", "role"));

    private static ClaimsPrincipal LogReader() => new(new ClaimsIdentity([
        new Claim(BasicClaimTypes.Subject, Guid.NewGuid().ToString()),
        new Claim(BasicClaimTypes.Scope, IdentityEndpoints.Scope),
        new Claim("client_id", "backoffice-app"),
        new Claim("role", BasicRoleNames.Administrator)
    ], "Dummy", "name", "role"));
}
