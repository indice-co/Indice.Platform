using Indice.Features.Identity.Server.Manager.Models;
using Indice.Features.Identity.Server.Manager.Validation;
using Xunit;

namespace Indice.Features.Identity.Tests;

public class ClientRedirectUriValidationTests
{
    [Theory]
    [InlineData("https://app.example.com/signin-oidc")]
    [InlineData("http://localhost:5000/callback")]
    [InlineData("http://127.0.0.1:51004/callback")]
    [InlineData("http://[::1]:5000/callback")]
    [InlineData("HTTPS://APP.EXAMPLE.COM/cb")]
    [InlineData("https://app.example.com/cb?tenant=1")]
    [InlineData("de-mobile://auth-callback")]
    [InlineData("com.example.app:/oauth2redirect")]
    [InlineData("  my-app://callback  ")]
    public void IsValid_AcceptedUri_ReturnsTrue(string uri) {
        Assert.True(ClientRedirectUriValidation.IsValid(uri));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("notaurl")]
    [InlineData("app.example.com")]
    [InlineData("localhost:5000/callback")]
    [InlineData("foo:bar")]
    [InlineData("de-mobile://")]
    [InlineData("de-mobile:///callback")]
    [InlineData("http:/app.example.com/cb")]
    [InlineData("1abc://x")]
    [InlineData("https://app.example.com/cb#fragment")]
    [InlineData("https://app.example.com/a b")]
    [InlineData("javascript://%0aalert(document.cookie)")]
    [InlineData("JavaScript://%0aalert(1)")]
    [InlineData("javascript:/x/;alert(1)")]
    [InlineData("javascript:alert(1)")]
    [InlineData("java\tscript://%0aalert(1)")]
    [InlineData("data:/text/html,<script>alert(1)</script>")]
    [InlineData("vbscript://x")]
    [InlineData("file:///etc/passwd")]
    [InlineData("blob:/https://app.example.com/1")]
    public void IsValid_RejectedUri_ReturnsFalse(string? uri) {
        Assert.False(ClientRedirectUriValidation.IsValid(uri));
    }

    [Fact]
    public void CreateClientRequestValidator_AllowsMissingUris() {
        var result = new CreateClientRequestValidator().Validate(new CreateClientRequest { ClientId = "client" });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void CreateClientRequestValidator_RejectsDeniedSchemes() {
        var request = new CreateClientRequest {
            ClientId = "client",
            RedirectUri = "de-mobile://auth-callback",
            PostLogoutRedirectUri = "javascript://%0aalert(1)"
        };

        var result = new CreateClientRequestValidator().Validate(request);

        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateClientRequest.PostLogoutRedirectUri), error.PropertyName);
    }

    [Fact]
    public void UpdateClientUrlsValidator_ValidatesEachRedirectAndPostLogoutUri() {
        var request = new UpdateClientUrls {
            AllowedCorsOrigins = ["https://app.example.com"],
            RedirectUris = ["https://app.example.com/cb", "data:/text/html,x"],
            PostLogoutRedirectUris = ["de-mobile://logout", "vbscript://x"]
        };

        var result = new UpdateClientUrlsValidator().Validate(request);

        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.PropertyName == "RedirectUris[1]");
        Assert.Contains(result.Errors, e => e.PropertyName == "PostLogoutRedirectUris[1]");
    }

    [Fact]
    public void UpdateClientUrlsValidator_AllowsEmptyLists() {
        var result = new UpdateClientUrlsValidator().Validate(new UpdateClientUrls());

        Assert.True(result.IsValid);
    }
}
