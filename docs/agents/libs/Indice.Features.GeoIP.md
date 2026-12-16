# Indice.Features.GeoIP · v8.64.1 · NuGet: Indice.Features.GeoIP
<!-- generated:start -->
**Depends on:** Indice.Common (plus `MaxMind.GeoIP2`: 5.4.1 on net8/net9, 6.1.0 on net10)
**Register:** `services.AddGeoIPResolver()`. Source: src/Indice.Features.GeoIP/GeoIPFeatureExtensions.cs (namespace `Microsoft.Extensions.DependencyInjection`). It is idempotent (`TryAdd*`): the three database readers are singletons and `IPAddressLocator` is scoped.
**Options:** none. The GeoLite2 City, Country and ASN `.mmdb` databases are embedded in the assembly. There is no config, key, or download at runtime.
**Key types:**
- `IPAddressLocator.GetLocationMetadata(IPAddress)` → `IPAddressLocation`. The main call. It is sealed and has no interface.
- `IPAddressLocation`: `IPAddress`, `CityName`, `Subdivisions`, `CountryName`, `CountryIsoCode`, `PostalCode`, `Continent`, `Asn`, `AsOrganization`, `Coordinates` (`GeoPoint` from Indice.Common). `ToString()` gives a display string.
- `IPAddressExtensions.IsPrivate(this IPAddress)` (namespace `Indice.Features.GeoIP.Extensions`): RFC 1918 IPv4 ranges, plus IPv6 link-local and site-local
- `CityDatabaseReader`, `CountryDatabaseReader`, `AsnDatabaseReader` (namespace `Indice.Features.GeoIP.GeoLite2`): MaxMind `DatabaseReader` subclasses over the embedded resources
**Extension points:** none. Both `IPAddressLocator` and the readers are `sealed`, and there is no interface to replace.
**Endpoints:** none
**Tests:** test/Indice.Feature.GeoIP.Tests (singular "Feature"; `IsPrivate` only). Lookup test: test/Indice.Features.Identity.Tests/IPLocatorTests.cs
<!-- generated:end -->

## Use when / don't use when   <!-- review -->
| Need | Use | Instead of |
|---|---|---|
| Country, city, ASN or coordinates for a client IP, offline | `AddGeoIPResolver()` + `IPAddressLocator` | a call to an external geo-IP HTTP API, or a new MaxMind wrapper |
| A check for whether an IP is private or LAN | `ipAddress.IsPrivate()` | hand-written CIDR checks |
| Distance between two locations (e.g. impossible travel) | `GeoPoint.Distance(GeoPoint)` in Indice.Common (Haversine, km) | a new geo-math helper |

Truly cross-cutting. Consumers: Identity.Core (account and password event handlers), Identity.SignInLogs (`LocationEnricher`, `ImpossibleTravelDetector`), Risk.Core (`RiskMapper`, `RiskService`, `RiskStoreService`) and ActivityLogs (`LocationEnricher`).

## Usage (from real code)
```csharp
public static DbRiskEvent ToRiskEvent(RiskModel model, IPAddressLocator ipAddressLocator) {
    IPAddressLocation? location = null;
    Point? coordinates = null;
    if (IPAddress.TryParse(model.IpAddress, out var ipAddress)) {
        location = ipAddressLocator.GetLocationMetadata(ipAddress);
    }
    if (location?.Coordinates is not null) {
        var geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        coordinates = geometryFactory.CreatePoint(new Coordinate(location.Coordinates.Longitude, location.Coordinates.Latitude));
    }
```
Source: src/Indice.Features.Risk.Core/Services/RiskMapper.cs. The registration is in src/Indice.Features.Risk.Core/Extensions/IServiceCollectionExtensions.cs (`services.AddGeoIPResolver()`).

## Gotchas
- **Loopback and private IPs return empty.** For these, `GetLocationMetadata` returns an `IPAddressLocation` with only `IPAddress` set. Expect empty location data in local development and behind proxies, unless forwarded headers are applied first.
- **Never pass `null`.** The parameter is non-nullable, and `IPAddress.IsLoopback(null)` throws. Identity.Core's handlers pass `HttpContext.Connection.RemoteIpAddress!` (e.g. src/Indice.Features.Identity.Core/UserPasswordChangedEventHandler.cs). Check for `null` first, or use `IPAddress.TryParse` as Risk and ActivityLogs do.
- **Large package.** Three GeoLite2 databases are embedded *and* copied to the output (`CopyToOutputDirectory=Always` on `EmbeddedResource`). Each reader loads its database on first resolve and keeps it in memory for the life of the process.
- **Monthly data refresh.** `.github/workflows/update-geoip.yml` updates the data on the 1st of each month and stamps src/Indice.Features.GeoIP/GeoLite2/.maxmind-releases.json. Fresh data reaches consumers only through a new package release.
- **GeoLite2 licence.** MaxMind's licence and attribution terms apply: see `GeoLite2/LICENSE.txt` and `GeoLite2/COPYRIGHT.txt`.
- **MaxMind major version differs by TFM.** `MaxMind.GeoIP2` is 6.x on net10.0 and 5.x on net8/net9. Keep code that touches the readers compiling against both.
