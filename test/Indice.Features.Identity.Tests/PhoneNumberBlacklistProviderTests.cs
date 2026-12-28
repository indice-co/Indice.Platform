using System.Diagnostics;
using Indice.Features.Identity.Core.Data.Models;
using Indice.Features.Identity.Core.PhoneNumberValidation;
using Indice.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;

namespace Indice.Features.Identity.Tests;

public sealed class PhoneNumberBlacklistProviderTests
{
    private const string ResourceName =
        "Indice.Features.Identity.Core.PhoneNumberValidation.Resources.phones-blacklist.conf";

    private readonly Mock<UserManager<User>> _userManager;

    public PhoneNumberBlacklistProviderTests() {
        var userStore = new Mock<IUserStore<User>>();

        _userManager = new Mock<UserManager<User>>(
            userStore.Object,
            null!, null!, null!, null!, null!, null!, null!, null!
        );
    }

    [Fact]
    public async Task AddPhoneNumberBlacklistValidator_RegistersCompositeProviderAndBothSources() {
        var directoryPath = CreateTempDirectory();
        var hostStarted = false;

        try {
            var configuredNumber = "+306912345678";
            var fileNumber = GetNumbersNotInEmbeddedBlacklist(1)[0];
            var embeddedNumber = ReadEmbeddedBlacklist().First();

            await File.WriteAllTextAsync(
                Path.Combine(directoryPath, "blocked.conf"),
                fileNumber);

            var configuration = CreateConfiguration(directoryPath);

            using var host = new HostBuilder()
                .ConfigureServices(services => {
                    services.AddLogging();

                    var identityBuilder = services.AddIdentityCore<User>();

                    identityBuilder.AddPhoneNumberBlacklistValidator<User>(
                        configuration,
                        options => {
                            options.Enabled = true;
                            options.Numbers = configuredNumber;
                        });
                })
                .Build();

            await host.StartAsync();
            hostStarted = true;

            await using var scope = host.Services.CreateAsyncScope();

            var serviceProvider = scope.ServiceProvider;

            var providers = serviceProvider
                .GetRequiredService<IEnumerable<IPhoneNumberBlacklistProvider>>()
                .ToList();

            var composite = Assert.IsType<CompositePhoneNumberBlacklistProvider>(
                Assert.Single(providers));

            var configurationProvider = serviceProvider
                .GetRequiredService<ConfigurationPhoneNumberBlacklistProvider>();

            var fileProvider = serviceProvider
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.True(
                configurationProvider.IsPhoneNumberBlacklisted(configuredNumber));

            Assert.True(
                fileProvider.IsPhoneNumberBlacklisted(fileNumber));

            Assert.True(
                fileProvider.IsPhoneNumberBlacklisted(embeddedNumber));

            Assert.True(
                composite.IsPhoneNumberBlacklisted(configuredNumber));

            Assert.True(
                composite.IsPhoneNumberBlacklisted(fileNumber));

            Assert.False(
                composite.IsPhoneNumberBlacklisted("+306999999999"));

            var validators = serviceProvider
                .GetRequiredService<IEnumerable<IUserValidator<User>>>()
                .ToList();

            var validator = validators
                .OfType<PhoneNumberBlacklistValidator<User>>()
                .Single();

            var configuredResult = await validator.ValidateAsync(
                _userManager.Object,
                new User { PhoneNumber = configuredNumber });

            Assert.False(configuredResult.Succeeded);

            var fileResult = await validator.ValidateAsync(
                _userManager.Object,
                new User { PhoneNumber = fileNumber });

            Assert.False(fileResult.Succeeded);
        } finally {
            // Stop only if host startup completed successfully.
            try {
                // host is declared inside the try, so its lifetime is managed there.
            } finally {
                if (Directory.Exists(directoryPath)) {
                    Directory.Delete(directoryPath, recursive: true);
                }
            }
        }
    }

    #region Configuration provider

    [Fact]
    public void ConfigProvider_ReturnsTrue_WhenNumberIsConfigured() {
        var provider = CreateConfigProvider(
            "+306912345678,+447700900123");

        Assert.True(provider.IsPhoneNumberBlacklisted("+306912345678"));
        Assert.True(provider.IsPhoneNumberBlacklisted("+447700900123"));
    }

    [Fact]
    public void ConfigProvider_ReturnsFalse_WhenNumberIsNotConfigured() {
        var provider = CreateConfigProvider("+306912345678");

        Assert.False(provider.IsPhoneNumberBlacklisted("+306999999999"));
    }

    [Fact]
    public void ConfigProvider_NormalizesConfiguredNumbers() {
        var provider = CreateConfigProvider("00306912345678");

        Assert.True(provider.IsPhoneNumberBlacklisted("+306912345678"));
    }

    [Fact]
    public void ConfigProvider_IgnoresInvalidConfiguredNumbers() {
        var provider = CreateConfigProvider("invalid,+306912345678");

        Assert.True(provider.IsPhoneNumberBlacklisted("+306912345678"));
        Assert.False(provider.IsPhoneNumberBlacklisted("+306999999999"));
    }

    [Fact]
    public void ConfigProvider_HandlesEmptyConfiguration() {
        var provider = CreateConfigProvider(null);

        Assert.False(provider.IsPhoneNumberBlacklisted("+306912345678"));
    }

    #endregion

    #region File provider

    [Fact]
    public async Task FileProvider_LoadsEmbeddedAndExternalNumbers() {
        var directoryPath = CreateTempDirectory();

        var fileNumber = GetNumbersNotInEmbeddedBlacklist(1)[0];
        var embeddedNumber = ReadEmbeddedBlacklist().First();

        await File.WriteAllTextAsync(
            Path.Combine(directoryPath, "blocked.conf"),
            fileNumber);

        using var host = CreateRefreshHost(
            new FilePhoneNumberBlacklistProvider(),
            directoryPath);

        try {
            await host.StartAsync();

            var provider = host.Services
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.True(provider.IsPhoneNumberBlacklisted(fileNumber));
            Assert.True(provider.IsPhoneNumberBlacklisted(embeddedNumber));
        } finally {
            await host.StopAsync();
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    [Fact]
    public async Task FileProvider_ReturnsFalse_WhenNumberIsNotBlacklisted() {
        var directoryPath = CreateTempDirectory();

        var phoneNumber = GetNumbersNotInEmbeddedBlacklist(1)[0];

        using var host = CreateRefreshHost(
            new FilePhoneNumberBlacklistProvider(),
            directoryPath);

        try {
            await host.StartAsync();

            var provider = host.Services
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.False(provider.IsPhoneNumberBlacklisted(phoneNumber));
        } finally {
            await host.StopAsync();
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    [Fact]
    public async Task FileProvider_NormalizesInput() {
        var directoryPath = CreateTempDirectory();

        var phoneNumber = GetNumbersNotInEmbeddedBlacklist(1)[0];

        var internationalPrefix = "00" + phoneNumber[1..];

        await File.WriteAllTextAsync(
            Path.Combine(directoryPath, "blocked.conf"),
            internationalPrefix);

        using var host = CreateRefreshHost(
            new FilePhoneNumberBlacklistProvider(),
            directoryPath);

        try {
            await host.StartAsync();

            var provider = host.Services
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.True(provider.IsPhoneNumberBlacklisted(phoneNumber));
        } finally {
            await host.StopAsync();
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    [Fact]
    public async Task FileProvider_IgnoresInvalidEntries() {
        var directoryPath = CreateTempDirectory();

        var phoneNumber = GetNumbersNotInEmbeddedBlacklist(1)[0];

        await File.WriteAllTextAsync(
            Path.Combine(directoryPath, "blocked.conf"),
            $"invalid\n{phoneNumber}\nnot-a-number");

        using var host = CreateRefreshHost(
            new FilePhoneNumberBlacklistProvider(),
            directoryPath);

        try {
            await host.StartAsync();

            var provider = host.Services
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.True(provider.IsPhoneNumberBlacklisted(phoneNumber));
            Assert.False(provider.IsPhoneNumberBlacklisted("+306999999999"));
        } finally {
            await host.StopAsync();
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    #endregion

    #region Refresh service

    [Fact]
    public async Task FileProvider_RefreshesWhenFileChanges() {
        var directoryPath = CreateTempDirectory();

        var numbers = GetNumbersNotInEmbeddedBlacklist(2);

        var originalNumber = numbers[0];
        var updatedNumber = numbers[1];

        var filePath = Path.Combine(directoryPath, "blocked.conf");

        await File.WriteAllTextAsync(filePath, originalNumber);

        using var host = CreateRefreshHost(
            new FilePhoneNumberBlacklistProvider(),
            directoryPath);

        try {
            await host.StartAsync();

            var provider = host.Services
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.True(provider.IsPhoneNumberBlacklisted(originalNumber));
            Assert.False(provider.IsPhoneNumberBlacklisted(updatedNumber));

            // Replace existing file contents.
            await File.WriteAllTextAsync(filePath, updatedNumber);

            await WaitUntilAsync(
                () => provider.IsPhoneNumberBlacklisted(updatedNumber),
                TimeSpan.FromSeconds(10));

            Assert.True(provider.IsPhoneNumberBlacklisted(updatedNumber));
            Assert.False(provider.IsPhoneNumberBlacklisted(originalNumber));
        } finally {
            await host.StopAsync();
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    [Fact]
    public async Task FileProvider_RefreshesWhenFileIsDeleted() {
        var directoryPath = CreateTempDirectory();

        var phoneNumber = GetNumbersNotInEmbeddedBlacklist(1)[0];

        var filePath = Path.Combine(directoryPath, "blocked.conf");

        await File.WriteAllTextAsync(filePath, phoneNumber);

        using var host = CreateRefreshHost(
            new FilePhoneNumberBlacklistProvider(),
            directoryPath);

        try {
            await host.StartAsync();

            var provider = host.Services
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.True(provider.IsPhoneNumberBlacklisted(phoneNumber));

            File.Delete(filePath);

            await WaitUntilAsync(
                () => !provider.IsPhoneNumberBlacklisted(phoneNumber),
                TimeSpan.FromSeconds(10));

            Assert.False(provider.IsPhoneNumberBlacklisted(phoneNumber));
        } finally {
            await host.StopAsync();
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    [Fact]
    public async Task FileProvider_RefreshesWhenNewFileIsAdded() {
        var directoryPath = CreateTempDirectory();

        var phoneNumber = GetNumbersNotInEmbeddedBlacklist(1)[0];

        using var host = CreateRefreshHost(
            new FilePhoneNumberBlacklistProvider(),
            directoryPath);

        try {
            await host.StartAsync();

            var provider = host.Services
                .GetRequiredService<FilePhoneNumberBlacklistProvider>();

            Assert.False(provider.IsPhoneNumberBlacklisted(phoneNumber));

            await File.WriteAllTextAsync(
                Path.Combine(directoryPath, "new-blocked.conf"),
                phoneNumber);

            await WaitUntilAsync(
                () => provider.IsPhoneNumberBlacklisted(phoneNumber),
                TimeSpan.FromSeconds(10));

            Assert.True(provider.IsPhoneNumberBlacklisted(phoneNumber));
        } finally {
            await host.StopAsync();
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    #endregion

    #region Helpers

    private static ConfigurationPhoneNumberBlacklistProvider CreateConfigProvider(
        string? numbers) {
        return new ConfigurationPhoneNumberBlacklistProvider(
            Options.Create(new PhoneNumberBlacklistOptions {
                Numbers = numbers
            }));
    }

    private static IHost CreateRefreshHost(
        FilePhoneNumberBlacklistProvider provider,
        string directoryPath) {
        return new HostBuilder()
            .ConfigureServices(services => {
                services.AddLogging();

                services.AddSingleton(provider);

                services.Configure<PhoneNumberBlacklistOptions>(options => {
                    options.DirectoryPath = directoryPath;
                    options.SearchPattern = "*.conf";
                    options.RefreshSeconds = 5;
                });

                services.AddHostedService<FilePhoneNumberBlacklistRefreshService>();
            })
            .Build();
    }

    private static IConfiguration CreateConfiguration(string directoryPath) {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> {
                [$"{PhoneNumberBlacklistOptions.SectionName}:DirectoryPath"] =
                    directoryPath,

                [$"{PhoneNumberBlacklistOptions.SectionName}:SearchPattern"] =
                    "*.conf",

                [$"{PhoneNumberBlacklistOptions.SectionName}:RefreshSeconds"] =
                    "5"
            })
            .Build();
    }

    private static string CreateTempDirectory() {
        var directoryPath = Path.Combine(
            Path.GetTempPath(),
            "PhoneNumberBlacklistTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directoryPath);

        return directoryPath;
    }

    private static HashSet<string> ReadEmbeddedBlacklist() {
        var assembly = typeof(FilePhoneNumberBlacklistProvider).Assembly;

        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource not found: {ResourceName}");

        using var reader = new StreamReader(stream);

        var blacklist = new HashSet<string>(StringComparer.Ordinal);

        while (reader.ReadLine() is { } line) {
            if (PhoneNumber.TryParse(line.Trim(), out var normalized)) {
                blacklist.Add(normalized.ToString("O"));
            }
        }

        return blacklist;
    }

    private static IReadOnlyList<string> GetNumbersNotInEmbeddedBlacklist(int count) {
        var embeddedNumbers = ReadEmbeddedBlacklist();
        var result = new List<string>(count);

        for (var i = 0; i < 1000 && result.Count < count; i++) {
            var candidate = $"+306999999{i:D3}";

            if (!PhoneNumber.TryParse(candidate, out var normalized)) {
                continue;
            }

            var canonical = normalized.ToString("O");

            if (embeddedNumbers.Contains(canonical) ||
                result.Contains(candidate, StringComparer.Ordinal)) {
                continue;
            }

            result.Add(candidate);
        }

        if (result.Count != count) {
            throw new InvalidOperationException(
                $"Could not generate {count} test numbers absent from the embedded blacklist.");
        }

        return result;
    }

    private static async Task WaitUntilAsync(
        Func<bool> condition,
        TimeSpan timeout) {
        var stopwatch = Stopwatch.StartNew();

        while (stopwatch.Elapsed < timeout) {
            if (condition()) {
                return;
            }

            await Task.Delay(50);
        }

        Assert.True(
            condition(),
            $"Expected blacklist refresh did not occur within {timeout}.");
    }

    #endregion
}