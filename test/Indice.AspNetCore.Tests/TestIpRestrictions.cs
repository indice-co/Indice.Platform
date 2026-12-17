using System.Net;
using Indice.AspNetCore.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Primitives;

namespace Indice.AspNetCore.Tests;

public class TestIpRestrictionsCidr
{
    [Fact]
    public async Task MiddlewareTest_ReturnsNotFoundForIngoredPaths() {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder => {
                webBuilder
                    .UseTestServer()
                    .ConfigureServices(services => {
                        services.AddClientIpRestrinctions(options => {
                            options.HttpStatusCode = HttpStatusCode.Forbidden;
                            options.AddIpAddressList("MyWhiteList", "192.168.1.5");
                            options.MapPath("/admin", "192.168.1.5");
                            options.MapPath("/login", "MyWhiteList");
                            options.IgnorePath("/login?ReturnUrl=", "POST");
                            options.IgnorePath("/login?ReturnUrl=", "GET");
                        });
                    })
                    .Configure(app => {
                        app.Use(async (context, next) => {
                            context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.10");
                            await next();
                        });
                        app.UseClientIpRestrictions();
                        app.Run(context => {
                            context.Response.StatusCode = StatusCodes.Status404NotFound;
                            return Task.CompletedTask;
                        });
                    });
            })
            .StartAsync(cancellationToken);

        using var client = host.GetTestClient();
        using var response = await client.GetAsync("/", cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        using var loginResponse = await client.GetAsync("/login", cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, loginResponse.StatusCode);

        using var adminResponse = await client.GetAsync("/admin", cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, adminResponse.StatusCode);

        using var nestedAdminResponse = await client.GetAsync("/admin/home", cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, nestedAdminResponse.StatusCode);

        var server = host.GetTestServer();
        server.BaseAddress = new Uri("https://example.com");
        var postContext = await server.SendAsync(c => {
            c.Request.Method = HttpMethods.Post;
            c.Request.Path = "/login";
            c.Request.QueryString = new QueryString("?returnUrl=/docs");
        }, cancellationToken);
        Assert.Equal(StatusCodes.Status404NotFound, postContext.Response.StatusCode);

        var getContext = await server.SendAsync(c => {
            c.Request.Method = HttpMethods.Get;
            c.Request.Path = "/login";
            c.Request.QueryString = new QueryString("?returnUrl=/docs");
        }, cancellationToken);
        Assert.Equal(StatusCodes.Status404NotFound, getContext.Response.StatusCode);

        var putContext = await server.SendAsync(c => {
            c.Request.Method = HttpMethods.Put;
            c.Request.Path = "/login";
            c.Request.QueryString = new QueryString("?returnUrl=/docs");
        }, cancellationToken);
        Assert.Equal(StatusCodes.Status403Forbidden, putContext.Response.StatusCode);
    }
    [Theory]
    [InlineData("192.168.1.5", HttpStatusCode.OK)]
    [InlineData("192.168.1.6", HttpStatusCode.Forbidden)]
    [InlineData("2001:db8::5", HttpStatusCode.OK)]
    [InlineData("2001:db8::6", HttpStatusCode.Forbidden)]
    public async Task Middleware_MatchesPlainIpAddressesWithoutCidrPrefix(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", "192.168.1.5;2001:db8::5"));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("192.168.1.0", HttpStatusCode.OK)]
    [InlineData("192.168.1.1", HttpStatusCode.OK)]
    [InlineData("192.168.1.255", HttpStatusCode.OK)]
    [InlineData("192.168.2.0", HttpStatusCode.Forbidden)]
    public async Task Middleware_MatchesIpv4CidrIncludingBothBoundaries(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", "192.168.1.0/24"));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("192.0.2.64", HttpStatusCode.OK)]
    [InlineData("192.0.2.127", HttpStatusCode.OK)]
    [InlineData("192.0.2.63", HttpStatusCode.Forbidden)]
    [InlineData("192.0.2.128", HttpStatusCode.Forbidden)]
    public async Task Middleware_MatchesIpv4CidrWithNonByteAlignedPrefix(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", "192.0.2.64/26"));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("192.0.2.10", "192.0.2.129/24", HttpStatusCode.OK)]
    [InlineData("192.0.2.255", "192.0.2.129/24", HttpStatusCode.OK)]
    [InlineData("192.0.3.1", "192.0.2.129/24", HttpStatusCode.Forbidden)]
    [InlineData("2001:db8:abcd:127f::1", "2001:db8:abcd:127f::1234/57", HttpStatusCode.OK)]
    [InlineData("2001:db8:abcd:1280::1", "2001:db8:abcd:127f::1234/57", HttpStatusCode.Forbidden)]
    public async Task Middleware_NormalizesHostBitsBeforeCreatingIpNetwork(
        string remoteIpAddress,
        string configuredNetwork,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", configuredNetwork));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("192.0.2.15", "192.0.2.15/32", HttpStatusCode.OK)]
    [InlineData("192.0.2.16", "192.0.2.15/32", HttpStatusCode.Forbidden)]
    [InlineData("2001:db8::15", "2001:db8::15/128", HttpStatusCode.OK)]
    [InlineData("2001:db8::16", "2001:db8::15/128", HttpStatusCode.Forbidden)]
    public async Task Middleware_SupportsExplicitSingleAddressPrefixes(
        string remoteIpAddress,
        string configuredNetwork,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", configuredNetwork));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("2001:db8:abcd:1200::1", HttpStatusCode.OK)]
    [InlineData("2001:db8:abcd:127f::1", HttpStatusCode.OK)]
    [InlineData("2001:db8:abcd:1280::1", HttpStatusCode.Forbidden)]
    [InlineData("2001:db8:abcd:1300::1", HttpStatusCode.Forbidden)]
    public async Task Middleware_MatchesIpv6CidrWithNonByteAlignedPrefix(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", "2001:db8:abcd:1200::/57"));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("::ffff:192.0.2.10", "192.0.2.0/24", HttpStatusCode.OK)]
    [InlineData("192.0.2.10", "::ffff:192.0.2.0/120", HttpStatusCode.OK)]
    [InlineData("::ffff:192.0.3.10", "192.0.2.0/24", HttpStatusCode.Forbidden)]
    public async Task Middleware_TreatsIpv4AndIpv4MappedIpv6AsEquivalent(
        string remoteIpAddress,
        string allowedRange,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", allowedRange));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("192.168.1.5", HttpStatusCode.OK)]
    [InlineData("10.20.15.200", HttpStatusCode.OK)]
    [InlineData("2001:db8::5", HttpStatusCode.OK)]
    [InlineData("2001:db8:abcd::1", HttpStatusCode.OK)]
    [InlineData("10.21.0.1", HttpStatusCode.Forbidden)]
    [InlineData("2001:db9::1", HttpStatusCode.Forbidden)]
    public async Task Middleware_SupportsMixedPlainAddressesAndCidrRanges(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        const string allowedAddresses =
            "192.168.1.5;10.20.0.0/16;2001:db8::5;2001:db8:abcd::/48";

        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", allowedAddresses));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("10.10.0.1", HttpStatusCode.OK)]
    [InlineData("10.11.255.254", HttpStatusCode.OK)]
    [InlineData("10.12.0.1", HttpStatusCode.Forbidden)]
    [InlineData("2001:db8:10::1", HttpStatusCode.OK)]
    [InlineData("2001:db8:11::1", HttpStatusCode.Forbidden)]
    public async Task Middleware_SupportsCidrRangesInNamedIpLists(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => {
                options.AddIpAddressList("Office", "10.10.0.0/15");
                options.AddIpAddressList("Office", "2001:db8:10::/48");
                options.MapPath("/admin", "Office");
            });

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("203.0.113.10", HttpStatusCode.OK)]
    [InlineData("192.0.2.10", HttpStatusCode.OK)]
    [InlineData("2001:db8::1", HttpStatusCode.Forbidden)]
    public async Task Middleware_SupportsIpv4AnyAddressRange(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => options.MapPath("/admin", "0.0.0.0/0"));

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Fact]
    public async Task Middleware_UsesMostSpecificPathMappingWithCidrRanges() {
        var statusCode = await SendRequestAsync(
            "10.20.1.5",
            options => {
                options.MapPath("/admin", "10.0.0.0/8");
                options.MapPath("/admin/reports", "192.168.1.0/24");
            },
            "/admin/reports/monthly");

        Assert.Equal(HttpStatusCode.Forbidden, statusCode);
    }

    [Theory]
    [InlineData("10.20.1.5", HttpStatusCode.OK)]
    [InlineData("192.168.1.5", HttpStatusCode.OK)]
    [InlineData("172.16.1.5", HttpStatusCode.Forbidden)]
    public async Task Middleware_MergesMultipleCidrMappingsForSamePath(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => {
                options.MapPath("/admin", "10.0.0.0/8");
                options.MapPath("/admin", "192.168.0.0/16");
            });

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Theory]
    [InlineData("10.20.1.5", HttpStatusCode.OK)]
    [InlineData("192.168.1.5", HttpStatusCode.OK)]
    [InlineData("172.16.1.5", HttpStatusCode.Forbidden)]
    public async Task Middleware_MergesNamedListAndDirectCidrMappingForSamePath(
        string remoteIpAddress,
        HttpStatusCode expectedStatusCode) {
        var statusCode = await SendRequestAsync(
            remoteIpAddress,
            options => {
                options.AddIpAddressList("Office", "10.0.0.0/8");
                options.MapPath("/admin", "Office");
                options.MapPath("/admin", "192.168.0.0/16");
            });

        Assert.Equal(expectedStatusCode, statusCode);
    }

    [Fact]
    public void Options_TryMatchPreservesLegacyByteArrayContractForIpNetworkEntries() {
        var options = new ClientIpRestrictionOptions();
        options.MapPath(
            "/admin",
            "192.0.2.129/24;2001:db8:abcd:127f::1234/57");

        var matched = options.TryMatch(
            new PathString("/admin"),
            string.Empty,
            HttpMethods.Get,
            out var ipSafeList);

        Assert.True(matched);
        Assert.NotNull(ipSafeList);

        var expectedIpv4Network = new IPNetwork(IPAddress.Parse("192.0.2.0"), 24);
        var expectedIpv6Network = new IPNetwork(IPAddress.Parse("2001:db8:abcd:1200::"), 57);

        Assert.Contains(ipSafeList!, address =>
            address.SequenceEqual(expectedIpv4Network.BaseAddress.GetAddressBytes()));
        Assert.Contains(ipSafeList!, address =>
            address.SequenceEqual(expectedIpv6Network.BaseAddress.GetAddressBytes()));
    }

    [Fact]
    public async Task IpOverride_ContinuesToSupportPlainIpv4Address() {
        var context = CreateHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "192.0.2.15" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("192.0.2.15"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_ContinuesToSupportPlainIpv6Address() {
        var context = CreateHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "2001:db8::15" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("2001:db8::15"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_PreservesScopeIdForPlainScopedIpv6Address() {
        var expectedIpAddress = IPAddress.Parse("fe80::15%12");
        var context = CreateHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = expectedIpAddress.ToString() });

        await middleware.Invoke(context);

        var actualIpAddress = Assert.IsType<IPAddress>(context.Connection.RemoteIpAddress);
        Assert.Equal(expectedIpAddress, actualIpAddress);
        Assert.Equal(expectedIpAddress.ScopeId, actualIpAddress.ScopeId);
    }

    [Fact]
    public async Task IpOverride_PreservesScopeIdForScopedIpv6Cidr() {
        var context = CreateHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "fe80::abcd%12/64" });

        await middleware.Invoke(context);

        var actualIpAddress = Assert.IsType<IPAddress>(context.Connection.RemoteIpAddress);
        Assert.Equal(IPAddress.Parse("fe80::").GetAddressBytes(), actualIpAddress.GetAddressBytes());
        Assert.Equal(12, actualIpAddress.ScopeId);
    }

    [Fact]
    public async Task IpOverride_UsesNetworkAddressForIpv4Cidr() {
        var context = CreateHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "192.0.2.129/24" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("192.0.2.0"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_UsesNetworkAddressForIpv6Cidr() {
        var context = CreateHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "2001:db8:abcd:127f::1234/57" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("2001:db8:abcd:1200::"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_ReplacesForwardedForWhenEnabledAndPreservesOtherHeaderValues() {
        var originalRemoteIpAddress = IPAddress.Parse("203.0.113.10");
        var context = CreateHttpContext();
        context.Connection.RemoteIpAddress = originalRemoteIpAddress;
        context.Request.Headers["X-Forwarded-For"] = new StringValues(
            new[] { "198.51.100.10", "10.0.0.1" });

        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions {
                IpAddress = "192.0.2.129/24",
                UseForwardedFor = true
            });

        await middleware.Invoke(context);

        var forwardedFor = context.Request.Headers["X-Forwarded-For"];
        Assert.Equal("192.0.2.0", forwardedFor[0]);
        Assert.Equal("10.0.0.1", forwardedFor[1]);
        Assert.Equal(originalRemoteIpAddress, context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_FallsBackToRemoteIpWhenForwardedForHeaderIsMissing() {
        var context = CreateHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions {
                IpAddress = "192.0.2.0/24",
                UseForwardedFor = true
            });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("192.0.2.0"), context.Connection.RemoteIpAddress);
        Assert.False(context.Request.Headers.ContainsKey("X-Forwarded-For"));
    }

    private static DefaultHttpContext CreateHttpContext() => new() {
        RequestAborted = TestContext.Current.CancellationToken
    };

    private static async Task<HttpStatusCode> SendRequestAsync(
        string remoteIpAddress,
        Action<ClientIpRestrictionOptions> configure,
        string path = "/admin") {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = await CreateRestrictionHostAsync(remoteIpAddress, configure, cancellationToken);
        using var client = host.GetTestClient();
        using var response = await client.GetAsync(path, cancellationToken);
        return response.StatusCode;
    }

    private static async Task<IHost> CreateRestrictionHostAsync(
        string remoteIpAddress,
        Action<ClientIpRestrictionOptions> configure,
        CancellationToken cancellationToken) {
        var clientIpAddress = IPAddress.Parse(remoteIpAddress);

        return await new HostBuilder()
            .ConfigureWebHost(webBuilder => {
                webBuilder
                    .UseTestServer()
                    .ConfigureServices(services => {
                        services.AddClientIpRestrinctions(configure);
                    })
                    .Configure(app => {
                        app.Use(async (context, next) => {
                            context.Connection.RemoteIpAddress = clientIpAddress;
                            await next();
                        });
                        app.UseClientIpRestrictions();
                        app.Run(context => {
                            context.Response.StatusCode = StatusCodes.Status200OK;
                            return context.Response.WriteAsync("OK");
                        });
                    });
            })
            .StartAsync(cancellationToken);
    }
}

