using System.Collections.Frozen;
using Indice.Features.Identity.Core.Data.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace Indice.Features.Identity.Core.PasswordValidation;

/// <inheritdoc/>
public class NonCommonPasswordValidator : NonCommonPasswordValidator<User>
{
    /// <inheritdoc/>
    public NonCommonPasswordValidator(IEnumerable<IPasswordBlacklistProvider> providers) : base(providers) { }
}

/// <summary>A validator that checks if the user's password is a very common one and as a result easy to guess.</summary>
/// <typeparam name="TUser">The type of user instance.</typeparam>
public class NonCommonPasswordValidator<TUser> : IPasswordValidator<TUser> where TUser : User
{
    private readonly IEnumerable<IPasswordBlacklistProvider> _providers;

    /// <summary>Creates a new instance of <see cref="NonCommonPasswordValidator"/>.</summary>
    /// <param name="providers">The list of <see cref="IPasswordBlacklistProvider"/> providers to use.</param>
    public NonCommonPasswordValidator(IEnumerable<IPasswordBlacklistProvider> providers) {
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
    }

    /// <inheritdoc/>
    public async Task<IdentityResult> ValidateAsync(UserManager<TUser> manager, TUser user, string? password) {
        if (string.IsNullOrWhiteSpace(password) || await IsBlacklistedAsync(password)) {
            return IdentityResult.Failed((manager?.ErrorDescriber ?? new ExtendedIdentityErrorDescriber()).PasswordIsCommon());
        }
        return IdentityResult.Success;
    }

    /// <summary>Checks all available providers for blacklisted passwords.</summary>
    /// <param name="password">The given password.</param>
    /// <param name="cancellationToken">Indicates that the search process should no longer be continued.</param>
    /// <returns>True if blacklisted; otherwise false.</returns>
    public async Task<bool> IsBlacklistedAsync(string password, CancellationToken cancellationToken = default) {
        using var linkedTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var tasks = _providers.Select(x => x.ContainsAsync(password, linkedTokenSource.Token)).ToList();
        while (tasks.Count > 0 && !linkedTokenSource.IsCancellationRequested) {
            var finishedTask = await Task.WhenAny(tasks);
            tasks.Remove(finishedTask);
            if (finishedTask.Result) {
                linkedTokenSource.Cancel();
                return true;
            }
        }
        return false;
    }
}

/// <summary>Provides a source of blacklisted passwords.</summary>
public interface IPasswordBlacklistProvider
{
    /// <summary>Checks whether a password is blacklisted.</summary>
    /// <param name="password">The given password.</param>
    /// <param name="cancellationToken">Indicates that the search process should no longer be continued.</param>
    /// <returns>True if blacklisted; otherwise false.</returns>
    Task<bool> ContainsAsync(string password, CancellationToken cancellationToken = default);
}

/// <summary>A provider containing a hard-coded list of common passwords that cannot be used.</summary>
public class DefaultPasswordBlacklistProvider : IPasswordBlacklistProvider
{
    /// <summary>Gets the default list of blacklisted passwords.</summary>
    protected HashSet<string> Blacklist { get; } = new(StringComparer.Ordinal) {
        "12345", "123456", "123456789", "test1", "password", "12345678", "zinch", "g_czechout", "asdf", "qwerty", "1234567890", "1234567", "Aa123456.", "iloveyou", "1234", "abc123", "111111",
        "123123", "dubsmash", "test", "princess", "qwertyuiop", "sunshine", "BvtTest123", "11111", "letmein", "football", "admin", "welcome", "monkey", "login", "starwars", "dragon", "passw0rd",
        "master", "hello", "freedom", "whatever", "qazwsx", "trustno1", "654321", "jordan23", "harley", "password1", "666666", "!@#$%^&*", "charlie", "aa123456", "donald", "google", "facebook",
        "pass@123", "admin123", "12345678910", "p@ssw0rd", "aa@123456", "admintelecom", "admin@123", "112233"
    };

    /// <inheritdoc/>
    public Task<bool> ContainsAsync(string password, CancellationToken cancellationToken = default) => Task.FromResult(Blacklist.Contains(password));
}

/// <summary>A provider that gets blacklisted passwords from existing configuration settings.</summary>
public class ConfigPasswordBlacklistProvider : IPasswordBlacklistProvider
{
    /// <summary>Gets the configured list of blacklisted passwords.</summary>
    protected HashSet<string> Blacklist { get; }

    /// <inheritdoc/>
    public ConfigPasswordBlacklistProvider(IConfiguration configuration) {
        var list = configuration.GetSection($"{nameof(IdentityOptions)}:{nameof(IdentityOptions.Password)}:{nameof(Blacklist)}").Get<string[]>() ??
                   configuration.GetSection($"{nameof(PasswordOptions)}").GetValue<string[]>(nameof(Blacklist)) ??
                   [];
        Blacklist = new HashSet<string>(list, StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public Task<bool> ContainsAsync(string password, CancellationToken cancellationToken = default) => Task.FromResult(Blacklist.Contains(password));
}

/// <summary>Provides additional exact-match blacklisted passwords from local files and blob snapshots.</summary>
public sealed class FilePasswordBlacklistProvider : IPasswordBlacklistProvider
{
    private FrozenSet<string> _blacklist = new HashSet<string>(StringComparer.Ordinal).ToFrozenSet(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<bool> ContainsAsync(string password, CancellationToken cancellationToken = default) =>
        Task.FromResult(Volatile.Read(ref _blacklist).Contains(password));

    internal void Update(HashSet<string> blacklist) {
        ArgumentNullException.ThrowIfNull(blacklist);
        Volatile.Write(ref _blacklist, blacklist.ToFrozenSet(StringComparer.Ordinal));
    }
}
