using System.Net;
using System.Web;
using Indice.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Indice.AspNetCore.Middleware;

/// <summary>Provides programmatic configuration for the <see cref="ClientIpRestrictionMiddleware"/>.</summary>
public class ClientIpRestrictionOptions
{
    private const string DEFAULT_CONFIG_SECTION_KEY = "IpRestrictions";

    /// <summary>Default Configuration key</summary>
    internal string ConfigurationSectionName { get; private set; } = DEFAULT_CONFIG_SECTION_KEY;

    /// <summary>Paths that are exluded from <see cref="Mappings"/>, optionally based on provided HTTP method.</summary>
    internal Dictionary<string, string> IgnoredPaths { get; } = new Dictionary<string, string>(StringComparer.InvariantCultureIgnoreCase);
    /// <summary>Map of route paths and client ips that will excluded from any restrictions.</summary>
    internal Dictionary<string, string> Mappings { get; } = new Dictionary<string, string>(StringComparer.InvariantCultureIgnoreCase);
    /// <summary>Name value pair for lists of safe IP addresses and CIDR ranges and their friendly names.</summary>
    internal Dictionary<string, IPNetwork[]> IpAddressLists { get; } = new Dictionary<string, IPNetwork[]>(StringComparer.InvariantCultureIgnoreCase);

    /// <summary>Status code to use when a client ip is dened access. Defaults to <see cref="HttpStatusCode.Forbidden"/></summary>
    /// <remarks>For example this could be a <strong>404</strong> Not found as well as a <strong>403</strong> Forbidden.</remarks>
    public HttpStatusCode HttpStatusCode { get; set; } = HttpStatusCode.Forbidden;

    /// <summary>Toggles feature. Defaults to false</summary>
    public bool Disabled { get; set; }

    /// <summary>Adds new list of ips under a given name.</summary>
    /// <param name="name">The list name.</param>
    /// <param name="ipAddresses">A semicolon-delimited list of IP addresses and/or CIDR ranges, or the name of an existing list.</param>
    public ClientIpRestrictionOptions AddIpAddressList(string name, string ipAddresses) {
        IPNetwork[] ipRanges;
        if (IsIpList(ipAddresses)) {
            ipRanges = ipAddresses.Split(';').Select(IpNetworkHelper.Parse).ToArray();
        } else {
            ipRanges = IpAddressLists[ipAddresses];
        }

        if (!IpAddressLists.TryGetValue(name, out var existingRanges)) {
            IpAddressLists.Add(name, ipRanges);
        } else {
            IpAddressLists[name] = existingRanges.Concat(ipRanges).Distinct().ToArray();
        }
        return this;
    }

    internal void ClearUnusedLists() {
        foreach (var key in IpAddressLists.Keys.Except(Mappings.Values)) {
            IpAddressLists.Remove(key);
        }
    }

    /// <summary>Adds a new map entry to the dictionary of mappings. This will be picked up by the <see cref="ClientIpRestrictionMiddleware"/> in order to determine which ips are exempted from the restrictions.</summary>
    /// <param name="path">The path to map.</param>
    /// <param name="ipAddressesOrListName">An IP list name to use or a semicolon-delimited list of IP addresses and/or CIDR ranges.</param>
    /// <exception cref="ArgumentException">Thrown when the path ends with a '/'</exception>
    public ClientIpRestrictionOptions MapPath(PathString path, string ipAddressesOrListName) {
        if (path.HasValue && path.Value.EndsWith('/')) {
            throw new ArgumentException("The path must not end with a '/'", nameof(path));
        }
        if (path.HasValue) {
            var listName = ipAddressesOrListName;
            if (IsIpList(ipAddressesOrListName)) {
                // Internal list names must never look like IP addresses. A numeric hash can
                // be accepted by IPAddress.TryParse as a shorthand IPv4 address, causing a
                // subsequent merge to parse the name instead of resolving the existing list.
                listName = $"__ip-list-{Guid.NewGuid():N}";
                AddIpAddressList(listName, ipAddressesOrListName);
            }

            if (Mappings.TryGetValue(path.Value, out var oldListName)) {
                // Merge the already-parsed networks directly. This avoids re-interpreting
                // internal list names as IP addresses and keeps each mapping immutable.
                var mergedListName = $"__ip-list-{Guid.NewGuid():N}";
                IpAddressLists[mergedListName] = IpAddressLists[oldListName]
                    .Concat(IpAddressLists[listName])
                    .Distinct()
                    .ToArray();
                Mappings[path.Value] = mergedListName;
            } else {
                Mappings.Add(path.Value, listName);
            }
        }
        return this;
    }

    /// <summary>Excludes a mapped path, optionally based on the given HTTP method. If HTTP method is not specified, every request to this path will not be used by <see cref="ClientIpRestrictionMiddleware"/>.</summary>
    /// <param name="pathString">The path to exclude.</param>
    /// <param name="httpMethods">The HTTP methods to exclude for the given path.</param>
    public ClientIpRestrictionOptions IgnorePath(PathString pathString, params string[] httpMethods) {
        if (pathString.Value == null) {
            throw new ArgumentNullException(nameof(pathString), "Cannot ignore a null path.");
        }
        var path = pathString.Value.EnsureLeadingSlash().ToTemplatedDynamicPath();
        // No HTTP methods specified, so exclude just the path (implies that all HTTP methods will be excluded for this path).
        if (httpMethods?.Length == 0) {
            IgnoredPaths.Add(path, "*");
            return this;
        }
        // Validate HTTP method.
        // There are more of course, but this seems enough for our needs.
        foreach (var method in httpMethods!) {
            var isValidHttpMethod = HttpMethods.IsGet(method) || HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsDelete(method) || HttpMethods.IsPatch(method);
            if (!isValidHttpMethod) {
                throw new ArgumentException($"HTTP method {method} is not valid.");
            }
        }
        if (!IgnoredPaths.ContainsKey(path)) {
            IgnoredPaths.Add(path, string.Join('|', httpMethods));
        } else {
            var methods = IgnoredPaths[path].Split('|').Union(httpMethods);
            IgnoredPaths[path] = string.Join('|', methods);
        }
        return this;
    }

    /// <summary>Tries to find a matching path.</summary>
    /// <param name="path">The path to match.</param>
    /// <param name="queryString">The request query string added to the specified path</param>
    /// <param name="httpMethod">The HTTP method of the specified path.</param>
    /// <param name="ipSafeList">The network addresses to be whitelisted. For CIDR entries, each value is the network address.</param>
    public bool TryMatch(PathString path, string queryString, string httpMethod, out byte[][]? ipSafeList) {
        ipSafeList = null;
        if (!TryMatchRanges(path, queryString, httpMethod, out var ranges)) {
            return false;
        }
        ipSafeList = ranges!.Select(network => network.BaseAddress.GetAddressBytes()).ToArray();
        return true;
    }

    internal bool TryMatchRanges(PathString path, string queryString, string httpMethod, out IPNetwork[]? ipSafeList) {
        ipSafeList = null;
        if (Mappings.ContainsKey(path) && !InternalStringExtensions.IsIgnoredPath(IgnoredPaths, path, queryString, httpMethod)) {
            ipSafeList = IpAddressLists[Mappings[path]];
            return true;
        }
        var results = Mappings.Where(x => path.StartsWithSegments(x.Key));
        if (results.Any() && !InternalStringExtensions.IsIgnoredPath(IgnoredPaths, path, queryString, httpMethod)) {
            var iplistName = results.OrderByDescending(x => x.Key.Length).First().Value;
            ipSafeList = IpAddressLists[iplistName];
            return true;
        }
        return false;
    }

    /// <summary>Tries to find a matching path.</summary>
    /// <param name="httpContext">The path to match.</param>
    /// <param name="ipSafeList">The network addresses to be whitelisted for the current path.</param>
    public bool TryMatch(HttpContext httpContext, out byte[][]? ipSafeList) {
        var path = httpContext.Request.Path;
        var queryString =
            httpContext.Request.QueryString.HasValue ?
            HttpUtility.UrlDecode(httpContext.Request.QueryString.Value)
            : string.Empty;
        var httpMethod = httpContext.Request.Method;
        return TryMatch(path, queryString, httpMethod, out ipSafeList);
    }

    internal bool TryMatchRanges(HttpContext httpContext, out IPNetwork[]? ipSafeList) {
        var path = httpContext.Request.Path;
        var queryString =
            httpContext.Request.QueryString.HasValue ?
            HttpUtility.UrlDecode(httpContext.Request.QueryString.Value)
            : string.Empty;
        var httpMethod = httpContext.Request.Method;
        return TryMatchRanges(path, queryString, httpMethod, out ipSafeList);
    }

    /// <summary>Marks options to be loaded from from <see cref="IConfiguration"/>.</summary>
    /// <param name="sectionName">If null defaults to <strong>IPRestrictions</strong></param>
    /// <returns>Self</returns>
    public ClientIpRestrictionOptions LoadFromConfiguration(string? sectionName = null) {
        ConfigurationSectionName = sectionName ?? DEFAULT_CONFIG_SECTION_KEY;
        return this;
    }

    private static bool IsIpList(string ipAddressesOrListName) =>
        ipAddressesOrListName.Contains(';') || IpNetworkHelper.TryParse(ipAddressesOrListName, out _);
}


internal class ClientIpRestrictionRule
{
    public string Name { get; set; } = null!;
    public string Path { get; set; } = null!;
}

internal class ClientIpRestrictionIgnore
{
    public string Path { get; set; } = null!;
    public string HttpMethods { get; set; } = null!;
}
