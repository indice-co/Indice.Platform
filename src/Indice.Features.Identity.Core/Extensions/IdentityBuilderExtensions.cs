using System.Diagnostics.CodeAnalysis;
using Indice.Features.Identity.Core;
using Indice.Features.Identity.Core.Blacklists;
using Indice.Features.Identity.Core.Configuration;
using Indice.Features.Identity.Core.Data;
using Indice.Features.Identity.Core.Data.Models;
using Indice.Features.Identity.Core.Data.Stores;
using Indice.Features.Identity.Core.EmailValidation;
using Indice.Features.Identity.Core.Events;
using Indice.Features.Identity.Core.Models;
using Indice.Features.Identity.Core.PasswordValidation;
using Indice.Features.Identity.Core.PhoneNumberValidation;
using Indice.Features.Identity.Core.TokenProviders;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Indice.Services;


#if NET9_0_OR_GREATER
using Indice.Features.Identity.Core.TokenCleanup;
using Duende.IdentityServer.EntityFramework;
using Duende.IdentityServer.Services;
#endif

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Extensions on <see cref="IdentityBuilder"/>.</summary>
public static class IdentityBuilderExtensions
{
    /// <summary>Registers an instance of <see cref="ExtendedSignInManager{TUser}"/> along with required dependencies.</summary>
    /// <typeparam name="TUser">The type of <see cref="User"/> used by the identity system.</typeparam>
    /// <param name="builder">The type of builder for configuring identity services.</param>
    public static IdentityBuilder AddExtendedSignInManager<TUser>(this IdentityBuilder builder) where TUser : User {
        static Action<CookieAuthenticationOptions> AuthCookie(string cookieName) => options => {
            options.LoginPath = new PathString("/login");
            options.LogoutPath = new PathString("/logout");
            options.AccessDeniedPath = new PathString("/403");
            options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.None;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.Name = cookieName;
        };
        builder.Services
               .AddAuthentication()
               .AddCookie(ExtendedIdentityConstants.ExtendedValidationScheme, AuthCookie(ExtendedIdentityConstants.ExtendedValidationCookieName));
        builder.Services.TryAddTransient<IAuthenticationMethodProvider, AuthenticationMethodProviderInMemory>();
        builder.Services.TryAddSingleton<ISignInGuard<TUser>, SignInGuardNoOp<TUser>>();
        builder.AddSignInManager<ExtendedSignInManager<TUser>>();
        return builder;
    }

    /// <summary>Registers an instance of <see cref="ExtendedSignInManager{TUser}"/> along with required dependencies, using <see cref="User"/> class as a user type..</summary>
    /// <param name="builder">The type of builder for configuring identity services.</param>
    public static IdentityBuilder AddExtendedSignInManager(this IdentityBuilder builder) => builder.AddExtendedSignInManager<User>();

    /// <summary>Registers an instance of <see cref="ExtendedUserManager{TUser}"/> along with required dependencies.</summary>
    /// <typeparam name="TUser">The type of <see cref="User"/> used by the identity system.</typeparam>
    /// <param name="builder">The type of builder for configuring identity services.</param>
    public static IdentityBuilder AddExtendedUserManager<TUser>(this IdentityBuilder builder) where TUser : User, new() {
        builder.Services.AddGeoIPResolver();
        builder.Services.AddPlatformEventHandler<UserBlockedEvent, UserBlockedEventHandler>();
        builder.Services.AddPlatformEventHandler<UserLoginEvent, UserLoginEventHandler>();
        builder.Services.AddPlatformEventHandler<UserPasswordLoginEvent, UserPasswordLoginEventHandler>();
        builder.Services.AddPlatformEventHandler<SecurityNotificationEvent, SecurityNotificationEventHandler>();
        builder.Services.AddPlatformEventHandler<TwoFactorPreferenceChangedEvent, TwoFactorPreferenceChangedEventHandler>();
        builder.Services.AddPlatformEventHandler<PasswordChangedEvent, UserPasswordChangedEventHandler>();
        builder.Services.AddPlatformEventHandler<AccountLockedEvent, AccountLockedEventHandler>();
        builder.Services.AddPlatformEventHandler<PasswordSetEvent, UserPasswordSetEventHandler>();
        builder.Services.AddPlatformEventHandler<PasswordChangedEvent, RevokeGrantsOnPasswordChangeEventHandler>();
        builder.Services.AddPlatformEventHandler<PasswordSetEvent, RevokeGrantsOnPasswordChangeEventHandler>();
        builder.AddEntityFrameworkStores<ExtendedIdentityDbContext<TUser, Role>>()
               .AddUserStore<ExtendedUserStore<ExtendedIdentityDbContext<TUser, Role>, TUser, Role>>()
               .AddUserManager<ExtendedUserManager<TUser>>();
        return builder;
    }

    /// <summary>Registers an instance of <see cref="ExtendedUserManager{TUser}"/> along with required dependencies.</summary>
    /// <param name="builder">The type of builder for configuring identity services.</param>
    public static IdentityBuilder AddExtendedUserManager(this IdentityBuilder builder) => builder.AddExtendedUserManager<User>();

    /// <summary>
    /// Adds the <see cref="ExtendedPhoneNumberTokenProvider{TUser}"/> as the default phone provider.
    /// Make sure you call this method after using <see cref="AspNetCore.Identity.IdentityBuilderExtensions.AddDefaultTokenProviders(IdentityBuilder)"/>.
    /// </summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <param name="configuration">Represents a set of key/value application configuration properties.</param>
    /// <param name="configure">Action used to configure the <see cref="TotpOptions"/>.</param>
    /// <returns>The configured <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder AddExtendedPhoneNumberTokenProvider(this IdentityBuilder builder, IConfiguration configuration, Action<PhoneNumberTokenProviderTotpOptions>? configure = null) {
        var totpSection = configuration.GetSection(TotpOptions.Name);
        var totpPhoneSection = configuration.GetSection(PhoneNumberTokenProviderTotpOptions.Name);
        var totpOptions = new PhoneNumberTokenProviderTotpOptions {
            CodeDuration = totpPhoneSection.GetValue<int?>(nameof(PhoneNumberTokenProviderTotpOptions.CodeDuration)) ??
                           totpSection.GetValue<int?>(nameof(PhoneNumberTokenProviderTotpOptions.CodeDuration)) ??
                           TotpOptionsBase.DefaultCodeDuration,
            CodeLength = totpPhoneSection.GetValue<int?>(nameof(PhoneNumberTokenProviderTotpOptions.CodeLength)) ??
                         totpSection.GetValue<int?>(nameof(PhoneNumberTokenProviderTotpOptions.CodeLength)) ??
                         TotpOptionsBase.DefaultCodeLength,
            EnableDeveloperTotp = totpPhoneSection.GetValue<bool?>(nameof(PhoneNumberTokenProviderTotpOptions.EnableDeveloperTotp)) ??
                                  totpSection.GetValue<bool?>(nameof(PhoneNumberTokenProviderTotpOptions.EnableDeveloperTotp)) ??
                                  false
        };
        configure?.Invoke(totpOptions);
        builder.Services.Configure<PhoneNumberTokenProviderTotpOptions>(options => {
            options.CodeLength = totpOptions.CodeLength;
            options.CodeDuration = totpOptions.CodeDuration;
            options.EnableDeveloperTotp = totpOptions.EnableDeveloperTotp;
        });
        builder.AddTokenProvider(TokenOptions.DefaultPhoneProvider, typeof(DeveloperPhoneNumberTokenProvider<>).MakeGenericType(builder.UserType));
        return builder;
    }

    /// <summary>
    /// Adds the <see cref="ExtendedEmailTokenProvider{TUser}"/> as the default email provider.
    /// Make sure you call this method after using <see cref="AspNetCore.Identity.IdentityBuilderExtensions.AddDefaultTokenProviders(IdentityBuilder)"/>.
    /// </summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <param name="configuration">Represents a set of key/value application configuration properties.</param>
    /// <param name="configure">Action used to configure the <see cref="TotpOptions"/>.</param>
    /// <returns>The configured <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder AddExtendedEmailTokenProvider(this IdentityBuilder builder, IConfiguration configuration, Action<EmailTokenProviderTotpOptions>? configure = null) {
        var totpSection = configuration.GetSection(TotpOptions.Name);
        var totpEmailSection = configuration.GetSection(EmailTokenProviderTotpOptions.Name);
        var totpOptions = new EmailTokenProviderTotpOptions {
            CodeDuration = totpEmailSection.GetValue<int?>(nameof(EmailTokenProviderTotpOptions.CodeDuration)) ??
                           totpSection.GetValue<int?>(nameof(EmailTokenProviderTotpOptions.CodeDuration)) ??
                           TotpOptionsBase.DefaultCodeDuration,
            CodeLength = totpEmailSection.GetValue<int?>(nameof(EmailTokenProviderTotpOptions.CodeLength)) ??
                         totpSection.GetValue<int?>(nameof(EmailTokenProviderTotpOptions.CodeLength)) ??
                         TotpOptionsBase.DefaultCodeLength,
            EnableDeveloperTotp = totpEmailSection.GetValue<bool?>(nameof(EmailTokenProviderTotpOptions.EnableDeveloperTotp)) ??
                                  totpSection.GetValue<bool?>(nameof(EmailTokenProviderTotpOptions.EnableDeveloperTotp)) ??
                                  false
        };
        configure?.Invoke(totpOptions);
        builder.Services.Configure<EmailTokenProviderTotpOptions>(options => {
            options.CodeLength = totpOptions.CodeLength;
            options.CodeDuration = totpOptions.CodeDuration;
            options.EnableDeveloperTotp = totpOptions.EnableDeveloperTotp;
        });
        builder.AddTokenProvider(TokenOptions.DefaultEmailProvider, typeof(ExtendedEmailTokenProvider<>).MakeGenericType(builder.UserType));
        return builder;
    }

    /// <summary>Configures options for <see cref="ExtendedPhoneNumberTokenProvider{TUser}"/>.</summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <param name="configuration">Represents a set of key/value application configuration properties.</param>
    /// <param name="configure">Action used to configure the <see cref="TotpOptions"/>.</param>
    /// <returns>The configured <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder ConfigureExtendedPhoneNumberTokenProvider(this IdentityBuilder builder, IConfiguration configuration, Action<PhoneNumberTokenProviderTotpOptions>? configure = null) {
        var totpSection = configuration.GetSection(PhoneNumberTokenProviderTotpOptions.Name);
        var totpOptions = new PhoneNumberTokenProviderTotpOptions {
            CodeDuration = totpSection.GetValue<int?>(nameof(PhoneNumberTokenProviderTotpOptions.CodeDuration)) ?? TotpOptionsBase.DefaultCodeDuration,
            CodeLength = totpSection.GetValue<int?>(nameof(PhoneNumberTokenProviderTotpOptions.CodeLength)) ?? TotpOptionsBase.DefaultCodeLength
        };
        configure?.Invoke(totpOptions);
        builder.Services.PostConfigure<PhoneNumberTokenProviderTotpOptions>(options => {
            options.CodeLength = totpOptions.CodeLength;
            options.CodeDuration = totpOptions.CodeDuration;
        });
        return builder;
    }

    /// <summary>Configures options for <see cref="ExtendedEmailTokenProvider{TUser}"/>.</summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <param name="configuration">Represents a set of key/value application configuration properties.</param>
    /// <param name="configure">Action used to configure the <see cref="TotpOptions"/>.</param>
    /// <returns>The configured <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder ConfigureExtendedEmailTokenProvider(this IdentityBuilder builder, IConfiguration configuration, Action<EmailTokenProviderTotpOptions>? configure = null) {
        var totpSection = configuration.GetSection(EmailTokenProviderTotpOptions.Name);
        var totpOptions = new EmailTokenProviderTotpOptions {
            CodeDuration = totpSection.GetValue<int?>(nameof(EmailTokenProviderTotpOptions.CodeDuration)) ?? TotpOptionsBase.DefaultCodeDuration,
            CodeLength = totpSection.GetValue<int?>(nameof(EmailTokenProviderTotpOptions.CodeLength)) ?? TotpOptionsBase.DefaultCodeLength
        };
        configure?.Invoke(totpOptions);
        builder.Services.PostConfigure<EmailTokenProviderTotpOptions>(options => {
            options.CodeLength = totpOptions.CodeLength;
            options.CodeDuration = totpOptions.CodeDuration;
        });
        return builder;
    }

    /// <summary>Registers the <see cref="AuthenticationMethodProviderInMemory"/> which is an in-memory static provider for <see cref="IAuthenticationMethodProvider"/>.</summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <param name="authenticationMethod">An authentication method to apply in the identity system.</param>
    /// <param name="otherAuthenticationMethods">The authentication methods to apply in the identity system.</param>
    /// <returns>The configured <see cref="IdentityBuilder"/>.</returns>
    [Obsolete("This method is obsolete. Use AddAuthenticationMethodProvider with factory instead for better localization support. This method will be removed in a future version.", false)]
    public static IdentityBuilder AddAuthenticationMethodProvider(this IdentityBuilder builder, AuthenticationMethod authenticationMethod, params AuthenticationMethod[] otherAuthenticationMethods) {
        var allMethods = (otherAuthenticationMethods ?? []).Prepend(authenticationMethod).ToList();

        // Convert existing authentication method instances to configurations and use the factory pattern
        return builder.AddAuthenticationMethods(innerBuilder => {
            innerBuilder.UseInMemoryProvider(methods => {
                methods.AddRange(allMethods.Select(m => new AuthenticationMethodConfiguration {
                    MethodType = m.GetType(),
                    SupportsMfa = true,
                    Enabled = true
                }));
            });
        });
    }

    /// <summary>Registers the <see cref="AuthenticationMethodProviderInMemory"/> which is an in-memory static provider for <see cref="IAuthenticationMethodProvider"/>. Using the factory pattern with localization support via <see cref="IdentityMessageDescriber"/></summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <param name="configure">Action to configure authentication methods.</param>
    /// <returns>The configured <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder AddAuthenticationMethods(
        this IdentityBuilder builder,
        Action<AuthenticationMethodBuilder> configure) {
        var innerBuilder = new AuthenticationMethodBuilder(builder.Services);
        configure(innerBuilder);

        return builder;
    }

    /// <summary>
    /// Registers <see cref="NonCommonPasswordValidator{T}"/> as a password validator along with two <see cref="IPasswordBlacklistProvider"/>, the <see cref="DefaultPasswordBlacklistProvider"/>
    /// and <see cref="ConfigPasswordBlacklistProvider"/>.
    /// </summary>
    /// <typeparam name="TUser">The type of the <see cref="IdentityUser"/>.</typeparam>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <returns>The <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder AddNonCommonPasswordValidator<TUser>(this IdentityBuilder builder) where TUser : User =>
        AddNonCommonPasswordValidatorCore<TUser>(builder, null, null);

    /// <summary>Registers password blacklist validation and binds optional local-file and blob sources.</summary>
    public static IdentityBuilder AddNonCommonPasswordValidator<TUser>(
        this IdentityBuilder builder,
        IConfiguration configuration,
        Action<PasswordBlacklistOptions>? configureAction = null) where TUser : User {
        ArgumentNullException.ThrowIfNull(configuration);
        return AddNonCommonPasswordValidatorCore<TUser>(builder, configuration, configureAction);
    }

    /// <summary>
    /// Registers <see cref="NonCommonPasswordValidator"/> as a password validator along with two <see cref="IPasswordBlacklistProvider"/>, the <see cref="DefaultPasswordBlacklistProvider"/>
    /// and <see cref="ConfigPasswordBlacklistProvider"/>, using <see cref="User"/> class as a user type.
    /// </summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <returns>The <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder AddNonCommonPasswordValidator(this IdentityBuilder builder) => builder.AddNonCommonPasswordValidator<User>();

    /// <summary>Registers password blacklist validation for <see cref="User"/> and binds optional external sources.</summary>
    public static IdentityBuilder AddNonCommonPasswordValidator(
        this IdentityBuilder builder,
        IConfiguration configuration,
        Action<PasswordBlacklistOptions>? configureAction = null) =>
        builder.AddNonCommonPasswordValidator<User>(configuration, configureAction);

    /// <summary>Registers the recommended password validators: <see cref="NonCommonPasswordValidator"/>, <see cref="UnicodeCharactersPasswordValidator"/>, <see cref="PreviousPasswordAwareValidator"/> and <see cref="UserNameAsPasswordValidator"/>.</summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <returns>The <see cref="IdentityBuilder"/>.</returns>
    public static IdentityBuilder AddDefaultPasswordValidators(this IdentityBuilder builder) {
        builder.AddNonCommonPasswordValidator();
        builder.AddPasswordValidator<UnicodeCharactersPasswordValidator>();
        builder.AddPasswordValidator<PreviousPasswordAwareValidator<ExtendedIdentityDbContext<User, Role>, User, Role>>();
        builder.AddPasswordValidator<UserNameAsPasswordValidator>();
        return builder;
    }

    /// <summary>Registers the default password validators and binds password blacklist file/blob settings.</summary>
    public static IdentityBuilder AddDefaultPasswordValidators(
        this IdentityBuilder builder,
        IConfiguration configuration,
        Action<PasswordBlacklistOptions>? configurePasswordBlacklist = null) {
        builder.AddNonCommonPasswordValidator<User>(configuration, configurePasswordBlacklist);
        builder.AddPasswordValidator<UnicodeCharactersPasswordValidator>();
        builder.AddPasswordValidator<PreviousPasswordAwareValidator<ExtendedIdentityDbContext<User, Role>, User, Role>>();
        builder.AddPasswordValidator<UserNameAsPasswordValidator>();
        return builder;
    }

    /// <summary>
    /// Registers the <see cref="EmailDomainBlacklistValidator{TUser}"/> with optional enable/disable flag.
    /// By default, validation is enabled.
    /// </summary>
    /// <typeparam name="TUser">The type of user.</typeparam>
    /// <param name="builder">The identity builder.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="configureAction">An optional action to configure the <see cref="EmailBlacklistOptions"/>.</param>
    /// <returns>The identity builder.</returns>
    public static IdentityBuilder AddEmailDomainBlacklistValidator<TUser>(
        this IdentityBuilder builder,
        IConfiguration configuration,
        Action<EmailBlacklistOptions>? configureAction = null
    ) where TUser : User {
        var settings = BindIdentityOptions<EmailBlacklistOptions>(configuration, EmailBlacklistOptions.Name);
        configureAction?.Invoke(settings);
        var optionsBuilder = builder.Services.AddOptions<EmailBlacklistOptions>()
            .Configure(options => CopyEmailBlacklistOptions(settings, options));

        if (!settings.Enabled) {
            return builder;
        }
        optionsBuilder.Validate(IsValidEmailBlacklistOptions, "Invalid email blacklist source settings.").ValidateOnStart();

        AddBlacklistTextFileSource(builder.Services);
        builder.Services.TryAddSingleton<ConfigEmailDomainBlacklistProvider>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IEmailDomainBlacklistProvider, ConfigEmailDomainBlacklistProvider>());
        builder.Services.TryAddSingleton<FileEmailDomainBlacklistProvider>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IEmailDomainBlacklistProvider, FileEmailDomainBlacklistProvider>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, EmailDomainBlacklistRefreshService>());

        builder.AddUserValidator<EmailDomainBlacklistValidator<TUser>>();

        return builder;
    }

    /// <summary>
    /// Adds phone number blacklist validation to the specified identity builder.
    /// </summary>
    /// <typeparam name="TUser">The type of user to validate.</typeparam>
    /// <param name="builder">The identity builder.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="configureAction">An optional action used to configure phone number blacklist options.</param>
    /// <returns>The specified <paramref name="builder"/>.</returns>
    public static IdentityBuilder AddPhoneNumberBlacklistValidator<TUser>(
        this IdentityBuilder builder,
        IConfiguration configuration,
        Action<PhoneNumberBlacklistOptions>? configureAction = null) where TUser : User {
        var settings = BindIdentityOptions<PhoneNumberBlacklistOptions>(configuration, PhoneNumberBlacklistOptions.SectionName);
        configureAction?.Invoke(settings);
        var optionsBuilder = builder.Services.AddOptions<PhoneNumberBlacklistOptions>()
            .Configure(options => CopyPhoneBlacklistOptions(settings, options));

        if (!settings.Enabled) {
            return builder;
        }
        optionsBuilder.Validate(IsValidPhoneBlacklistOptions, "Invalid phone number blacklist source settings.").ValidateOnStart();

        AddBlacklistTextFileSource(builder.Services);
        builder.Services.TryAddSingleton<ConfigurationPhoneNumberBlacklistProvider>();
        builder.Services.TryAddSingleton<FilePhoneNumberBlacklistProvider>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IPhoneNumberBlacklistProvider, CompositePhoneNumberBlacklistProvider>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, FilePhoneNumberBlacklistRefreshService>());

        builder.AddUserValidator<PhoneNumberBlacklistValidator<TUser>>();

        return builder;
    }

    /// <summary>
    /// Registers <see cref="EmailDomainBlacklistValidator"/> using <see cref="User"/> as the user type.
    /// This is a convenience overload of <see cref="AddEmailDomainBlacklistValidator{TUser}(IdentityBuilder, IConfiguration, Action{EmailBlacklistOptions})"/>
    /// so you don’t need to specify the generic type explicitly.
    /// </summary>
    /// <param name="builder">The <see cref="IdentityBuilder"/> instance.</param>
    /// <param name="configuration">The application <see cref="IConfiguration"/> used to read the enable/disable flag and file path.</param>
    /// <returns>The <see cref="IdentityBuilder"/> instance, allowing further chaining.</returns>
    public static IdentityBuilder AddEmailDomainBlacklistValidator(
        this IdentityBuilder builder,
        IConfiguration configuration
    ) => builder.AddEmailDomainBlacklistValidator<User>(configuration);

    /// <summary>
    /// Adds phone number blacklist validation for the default <see cref="User"/> type.
    /// </summary>
    /// <param name="builder">The identity builder.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The specified <paramref name="builder"/>.</returns>
    public static IdentityBuilder AddPhoneNumberBlacklistValidator(
        this IdentityBuilder builder,
        IConfiguration configuration
    ) => builder.AddPhoneNumberBlacklistValidator<User>(configuration);

    /// <summary>Adds an overridden implementation of <see cref="IdentityMessageDescriber"/>.</summary>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    /// <remarks>The <see cref="IdentityMessageDescriber"/> is registered to defaults.</remarks>
    public static IdentityBuilder AddIdentityMessageDescriber(this IdentityBuilder builder) => builder.AddIdentityMessageDescriber<IdentityMessageDescriber>();

    /// <summary>Adds an overridden implementation of <see cref="IdentityMessageDescriber"/>.</summary>
    /// <typeparam name="TDescriber">The type of message describer.</typeparam>
    /// <param name="builder">Helper functions for configuring identity services.</param>
    public static IdentityBuilder AddIdentityMessageDescriber<TDescriber>(this IdentityBuilder builder) where TDescriber : IdentityMessageDescriber {
        builder.Services.AddScoped<IdentityMessageDescriber, TDescriber>();
        return builder;
    }

    /// <summary>
    /// Adds an <see cref="ExtendedIdentityErrorDescriber"/>.
    /// </summary>
    /// <typeparam name="TDescriber">The type of the error describer.</typeparam>
    /// <returns>The current <see cref="IdentityBuilder"/> instance.</returns>
    public static IdentityBuilder AddExtendedErrorDescriber<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TDescriber>(this IdentityBuilder builder) where TDescriber : ExtendedIdentityErrorDescriber {
        builder.Services.AddScoped<IdentityErrorDescriber, TDescriber>();
        builder.Services.AddScoped<ExtendedIdentityErrorDescriber, TDescriber>();
        return builder;
    }

    /// <summary>Adds an <see cref="IdentityErrorDescriber"/>.</summary>
    /// <returns>The current <see cref="IdentityBuilder"/> instance.</returns>
    /// <remarks>The <see cref="ExtendedIdentityErrorDescriber"/> is registered.</remarks>
    public static IdentityBuilder AddExtendedErrorDescriber(this IdentityBuilder builder) {
        builder.AddExtendedErrorDescriber<ExtendedIdentityErrorDescriber>();
        return builder;
    }

    private static IdentityBuilder AddNonCommonPasswordValidatorCore<TUser>(
        IdentityBuilder builder,
        IConfiguration? configuration,
        Action<PasswordBlacklistOptions>? configureAction) where TUser : User {
        PasswordBlacklistOptions? settings = null;
        if (configuration is not null) {
            settings = BindIdentityOptions<PasswordBlacklistOptions>(configuration, PasswordBlacklistOptions.SectionName);
            configureAction?.Invoke(settings);
            builder.Services.AddOptions<PasswordBlacklistOptions>()
                .Configure(options => CopyPasswordBlacklistOptions(settings, options))
                .Validate(IsValidPasswordBlacklistOptions, "Invalid password blacklist source settings.")
                .ValidateOnStart();
        }

        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IPasswordBlacklistProvider, DefaultPasswordBlacklistProvider>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IPasswordBlacklistProvider, ConfigPasswordBlacklistProvider>());

        if (settings is not null && HasExternalSources(settings.Directory, settings.BlobStorage)) {
            AddBlacklistTextFileSource(builder.Services);
            builder.Services.TryAddSingleton<FilePasswordBlacklistProvider>();
            builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IPasswordBlacklistProvider, FilePasswordBlacklistProvider>());
            builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, PasswordBlacklistRefreshService>());
        }

        builder.AddPasswordValidator<NonCommonPasswordValidator<TUser>>();
        return builder;
    }

    private static TOptions BindIdentityOptions<TOptions>(IConfiguration configuration, string sectionName)
        where TOptions : class, new() {
        var options = new TOptions();
        configuration.GetSection(sectionName).Bind(options);
        configuration.GetSection($"{nameof(IdentityOptions)}:{sectionName}").Bind(options);
        return options;
    }

    private static void AddBlacklistTextFileSource(IServiceCollection services) {
        services.TryAddSingleton<AzureClientFactory>();
        services.TryAddSingleton<IBlacklistTextFileSource, BlacklistTextFileSource>();
    }

    private static bool IsValidPhoneBlacklistOptions(PhoneNumberBlacklistOptions options) =>
        IsValidDirectory(options.Directory) &&
        IsValidSearchPattern(options.SearchPattern) &&
        options.RefreshSeconds >= 5 &&
        IsValidBlobStorage(options.BlobStorage);

    private static bool IsValidEmailBlacklistOptions(EmailBlacklistOptions options) =>
        IsValidDirectory(options.Directory) &&
        IsValidSearchPattern(options.SearchPattern) &&
        options.RefreshSeconds >= 5 &&
        IsValidBlobStorage(options.BlobStorage);

    private static bool IsValidPasswordBlacklistOptions(PasswordBlacklistOptions options) =>
        IsValidDirectory(options.Directory) &&
        IsValidSearchPattern(options.SearchPattern) &&
        options.RefreshSeconds >= 5 &&
        IsValidBlobStorage(options.BlobStorage);

    private static bool IsValidDirectory(string? directory) =>
        string.IsNullOrWhiteSpace(directory) || Path.IsPathFullyQualified(directory);

    private static bool IsValidSearchPattern(string? searchPattern) =>
        !string.IsNullOrWhiteSpace(searchPattern) &&
        !Path.IsPathRooted(searchPattern) &&
        !searchPattern.Contains('/') &&
        !searchPattern.Contains('\\');

    private static bool IsValidBlobStorage(BlacklistBlobStorageOptions? options) =>
        options is null ||
        (!string.IsNullOrWhiteSpace(options.ContainerName) &&
         !string.IsNullOrWhiteSpace(options.Prefix) &&
         !options.Prefix.StartsWith('/') &&
         !options.Prefix.Contains('\\'));

    private static bool HasExternalSources(string? directory, BlacklistBlobStorageOptions? blobStorage) =>
        !string.IsNullOrWhiteSpace(directory) || blobStorage is not null;

    private static void CopyPhoneBlacklistOptions(PhoneNumberBlacklistOptions source, PhoneNumberBlacklistOptions target) {
        target.Enabled = source.Enabled;
        target.Numbers = source.Numbers;
        target.Directory = source.Directory;
        target.SearchPattern = source.SearchPattern;
        target.RefreshSeconds = source.RefreshSeconds;
        target.BlobStorage = CloneBlobStorage(source.BlobStorage);
    }

    private static void CopyEmailBlacklistOptions(EmailBlacklistOptions source, EmailBlacklistOptions target) {
        target.Enabled = source.Enabled;
        target.Domains = source.Domains;
        target.Directory = source.Directory;
        target.SearchPattern = source.SearchPattern;
        target.RefreshSeconds = source.RefreshSeconds;
        target.BlobStorage = CloneBlobStorage(source.BlobStorage);
    }

    private static void CopyPasswordBlacklistOptions(PasswordBlacklistOptions source, PasswordBlacklistOptions target) {
        target.Directory = source.Directory;
        target.SearchPattern = source.SearchPattern;
        target.RefreshSeconds = source.RefreshSeconds;
        target.BlobStorage = CloneBlobStorage(source.BlobStorage);
    }

    private static BlacklistBlobStorageOptions? CloneBlobStorage(BlacklistBlobStorageOptions? source) =>
        source is null ? null : new BlacklistBlobStorageOptions {
            ContainerName = source.ContainerName,
            Prefix = source.Prefix
        };
}
