using System.Runtime.CompilerServices;
using System.Text;
using Indice.Features.Identity.Core.Blacklists;
using Indice.Features.Identity.Core.Configuration;
using Indice.Features.Identity.Core.EmailValidation;
using Indice.Features.Identity.Core.PasswordValidation;
using Indice.Features.Identity.Core.PhoneNumberValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Indice.Features.Identity.Tests;

public sealed class BlacklistStorageProviderTests
{
    [Fact]
    public async Task PhoneRefreshService_LoadsExternalEntriesAndKeepsLookupsInMemory() {
        var source = new MemoryTextFileSource(("phone-list.txt", "+306999991111\n# ignored\nnot-a-number"));
        var provider = new FilePhoneNumberBlacklistProvider();
        var service = new FilePhoneNumberBlacklistRefreshService(
            Options.Create(new PhoneNumberBlacklistOptions {
                BlobStorage = new BlacklistBlobStorageOptions { ContainerName = "blacklists", Prefix = "phone/" }
            }),
            provider,
            NullLogger<FilePhoneNumberBlacklistRefreshService>.Instance,
            source);

        await service.StartAsync(CancellationToken.None);
        try {
            Assert.True(provider.IsPhoneNumberBlacklisted("+306999991111"));
            Assert.True(provider.IsPhoneNumberBlacklisted("+30 699 999 1111"));
            Assert.Equal(1, source.ReadCount);
        } finally {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task EmailRefreshService_LoadsTrimmedCaseInsensitiveDomainsAndComments() {
        var source = new MemoryTextFileSource(("domains.txt", "# comment\n  BLOCKED.EXAMPLE  \n\n"));
        var provider = new FileEmailDomainBlacklistProvider();
        var service = new EmailDomainBlacklistRefreshService(
            Options.Create(new EmailBlacklistOptions {
                BlobStorage = new BlacklistBlobStorageOptions { ContainerName = "blacklists", Prefix = "email-domains/" }
            }),
            provider,
            source,
            NullLogger<EmailDomainBlacklistRefreshService>.Instance);

        await service.StartAsync(CancellationToken.None);
        try {
            Assert.True(await provider.IsDomainBlacklistedAsync("blocked.example"));
            Assert.True(await provider.IsDomainBlacklistedAsync("BLOCKED.EXAMPLE"));
            Assert.False(await provider.IsDomainBlacklistedAsync("other.example"));
            Assert.Equal(1, source.ReadCount);
        } finally {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task PasswordRefreshService_PreservesExactStringsAndCaseSensitiveMatching() {
        var source = new MemoryTextFileSource(("passwords.txt", " #literal password# \nCaseSensitiveSecret\n"));
        var provider = new FilePasswordBlacklistProvider();
        var service = new PasswordBlacklistRefreshService(
            Options.Create(new PasswordBlacklistOptions {
                BlobStorage = new BlacklistBlobStorageOptions { ContainerName = "blacklists", Prefix = "passwords/" }
            }),
            provider,
            source,
            NullLogger<PasswordBlacklistRefreshService>.Instance);

        await service.StartAsync(CancellationToken.None);
        try {
            Assert.True((await provider.ContainsAsync(" #literal password# ")));
            Assert.False(await provider.ContainsAsync("#literal password#"));
            Assert.True(await provider.ContainsAsync("CaseSensitiveSecret"));
            Assert.False(await provider.ContainsAsync("casesensitivesecret"));
            Assert.Equal(1, source.ReadCount);
        } finally {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void AddDefaultPasswordValidators_RegistersExternalSourceAndUsesStorageConnection() {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> {
                ["PasswordBlacklist:BlobStorage:ContainerName"] = "identity-blacklists",
                ["PasswordBlacklist:BlobStorage:Prefix"] = "passwords/"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddIdentityCore<Indice.Features.Identity.Core.Data.Models.User>()
            .AddDefaultPasswordValidators(configuration, options => options.BlobStorage!.ContainerName = "override-blacklists");

        using var provider = services.BuildServiceProvider();
        var blacklistProviders = provider.GetServices<IPasswordBlacklistProvider>().ToList();
        var hostedServices = provider.GetServices<IHostedService>().ToList();
        var options = provider.GetRequiredService<IOptions<PasswordBlacklistOptions>>().Value;

        Assert.Contains(blacklistProviders, x => x is FilePasswordBlacklistProvider);
        Assert.Contains(hostedServices, x => x is PasswordBlacklistRefreshService);
        Assert.Equal("override-blacklists", options.BlobStorage?.ContainerName);
        Assert.Equal("StorageConnection", BlacklistBlobStorageOptions.ConnectionName);
    }

    private sealed class MemoryTextFileSource(params (string Name, string Content)[] files) : IBlacklistTextFileSource
    {
        public int ReadCount { get; private set; }

        public async IAsyncEnumerable<BlacklistTextFile> ReadAsync(
            string? directory,
            string searchPattern,
            BlacklistBlobStorageOptions? blobStorage,
            [EnumeratorCancellation] CancellationToken cancellationToken) {
            ReadCount++;
            foreach (var file in files) {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Yield();
                var stream = new MemoryStream(Encoding.UTF8.GetBytes(file.Content));
                try {
                    yield return new BlacklistTextFile(file.Name, stream);
                } finally {
                    stream.Dispose();
                }
            }
        }
    }
}
