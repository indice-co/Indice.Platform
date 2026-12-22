using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Indice.AspNetCore.Middleware;

/// <summary>A middleware used to debug access from an arbitrary IP</summary>
/// <remarks>This should only be used in test environments to debug the access from various client ips. A test scenario would be impossible travel detection.</remarks>
public class IpOverrideMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IpOverrideMiddlewareOptions _options;
    private readonly IPAddress? _ipAddress;

    /// <summary>
    /// Initializes a new instance of the <see cref="IpOverrideMiddleware"/> class.
    /// </summary>
    /// <param name="next">The next middleware in the request pipeline.</param>
    /// <param name="options">The configuration options for IP address overriding.</param>
    public IpOverrideMiddleware(RequestDelegate next, IpOverrideMiddlewareOptions options) {
        _next = next;
        _options = options ?? throw new ArgumentNullException(nameof(options));
        var ipAddressOption = _options.IpAddress?.Trim();
        if (!string.IsNullOrEmpty(ipAddressOption) &&
            !ipAddressOption.Contains('/') &&
            IPAddress.TryParse(ipAddressOption, out var literalAddress)) {
            // Keep the original IPAddress instance for plain IPv6 values so ScopeId is preserved.
            _ipAddress = literalAddress;
        } else {
            _ipAddress = IpNetworkHelper.TryParse(ipAddressOption, out var network)
                ? network.BaseAddress
                : null;
        }
    }

    /// <summary>
    /// Processes the current HTTP request, overriding the client IP address when configured.
    /// </summary>
    /// <param name="context">The HTTP context for the current request.</param>
    public Task Invoke(HttpContext context) {
        if (_ipAddress is not null) {
            if (_options.UseForwardedFor && context.Request.Headers.TryGetValue("X-Forwarded-For", out var xForwardedFor)) {
                var ips = xForwardedFor.ToArray();
                if (ips.Length > 0) {
                    ips[0] = _ipAddress.ToString();
                    context.Request.Headers["X-Forwarded-For"] = new StringValues(ips);
                } else {
                    context.Request.Headers["X-Forwarded-For"] = _ipAddress.ToString();
                }
            } else {
                context.Connection.RemoteIpAddress = _ipAddress;
            }
        }
        return _next(context);
    }
}

/// <summary>Options for the configuring the <see cref="IpOverrideMiddleware"/></summary>
public class IpOverrideMiddlewareOptions
{
    /// <summary>
    /// The client IP address or CIDR range to impersonate. When a CIDR range is supplied,
    /// its network address (the first address in the range) is used as the override IP.
    /// </summary>
    public string IpAddress { get; set; } = null!;
    /// <summary>
    /// True, when behind proxy
    /// </summary>
    public bool UseForwardedFor { get; set; }
}