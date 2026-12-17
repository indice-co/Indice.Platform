using System.Net;
using Indice.AspNetCore.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Primitives;

public class TestIpRestrictionsCidr
{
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

    [Fact]
    public async Task IpOverride_ContinuesToSupportPlainIpv4Address() {
        var context = new DefaultHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "192.0.2.15" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("192.0.2.15"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_ContinuesToSupportPlainIpv6Address() {
        var context = new DefaultHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "2001:db8::15" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("2001:db8::15"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_UsesNetworkAddressForIpv4Cidr() {
        var context = new DefaultHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "192.0.2.129/24" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("192.0.2.0"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_UsesNetworkAddressForIpv6Cidr() {
        var context = new DefaultHttpContext();
        var middleware = new IpOverrideMiddleware(
            _ => Task.CompletedTask,
            new IpOverrideMiddlewareOptions { IpAddress = "2001:db8:abcd:127f::1234/57" });

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("2001:db8:abcd:1200::"), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task IpOverride_ReplacesForwardedForWhenEnabledAndPreservesOtherHeaderValues() {
        var originalRemoteIpAddress = IPAddress.Parse("203.0.113.10");
        var context = new DefaultHttpContext();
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
        var context = new DefaultHttpContext();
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

    private static async Task<HttpStatusCode> SendRequestAsync(
        string remoteIpAddress,
        Action<ClientIpRestrictionOptions> configure,
        string path = "/admin") {
        using var host = await CreateRestrictionHostAsync(remoteIpAddress, configure);
        using var client = host.GetTestClient();
        using var response = await client.GetAsync(path);
        return response.StatusCode;
    }

    private static async Task<IHost> CreateRestrictionHostAsync(
        string remoteIpAddress,
        Action<ClientIpRestrictionOptions> configure) {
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
            .StartAsync(CancellationToken.None);
    }
}
