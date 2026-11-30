using EPiServer.DataAbstraction;
using EPiServer.DependencyInjection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Nergard.Opti.LinkStatus.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Nergard.Opti.LinkStatus.Acknowledgements;
using Nergard.Opti.LinkStatus.Columns;
using Nergard.Opti.LinkStatus.Export;
using Nergard.Opti.LinkStatus.LinkText;
using Nergard.Opti.LinkStatus.Services;

namespace Nergard.Opti.LinkStatus;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Link status (spec §8). Call after <c>AddCms()</c>. No configuration is required.
    /// Services are registered with TryAdd, so a host registration made before this call wins.
    /// </summary>
    public static IServiceCollection AddLinkStatus(
        this IServiceCollection services,
        Action<LinkStatusOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (!services.Any(d => d.ServiceType == typeof(IContentSoftLinkStatusService)))
        {
            throw new InvalidOperationException(
                "Link status: call services.AddLinkStatus() after services.AddCms(). " +
                "IContentSoftLinkStatusService is not registered yet.");
        }

        // Idempotent: a second call only adds its configure delegate; it must not wrap the status service twice.
        if (services.Any(d => d.ServiceType == typeof(LinkStatusMarker)))
        {
            if (configure is not null)
            {
                services.Configure(configure);
            }

            return services;
        }

        services.AddSingleton<LinkStatusMarker>();

        var options = services
            .AddOptions<LinkStatusOptions>()
            .BindConfiguration(LinkStatusOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        if (configure is not null)
        {
            options.Configure(configure);
        }

        options.PostConfigure(o =>
        {
            if (o.AllowedRoles.Length == 0)
            {
                o.AllowedRoles = [.. LinkStatusOptions.DefaultAllowedRoles];
            }

            if (o.PageSizes.Length == 0)
            {
                o.PageSizes = [.. LinkStatusOptions.DefaultPageSizes];
            }

            if (o.PatternEditorRoles.Length == 0)
            {
                o.PatternEditorRoles = [.. LinkStatusOptions.DefaultPatternEditorRoles];
            }
        });

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<LinkStatusOptions>, LinkStatusOptionsValidator>());

        // Access policy from AllowedRoles, read when authorization options are first built.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IConfigureOptions<AuthorizationOptions>, ConfigureAccessPolicy>());

        // Link text (spec §6.2.1): multi-implementation seam, hosts add their own.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ILinkTextResolver, XhtmlStringLinkTextResolver>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ILinkTextResolver, LinkItemCollectionLinkTextResolver>());
        services.TryAddSingleton<LinkLocator>();

        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ILinkStatusService, LinkStatusService>();

        // Exclude patterns (spec §6.3). The decorator is always registered — feature toggles may come
        // from config, which isn't readable here — and passes straight through when the feature is off.
        services.TryAddSingleton<IExcludePatternStore, DdsExcludePatternStore>();
        services.TryAddSingleton<ExcludePatternMatcher>();
        services.TryAddSingleton<SoftLinkSnapshot>();
        services.TryAddSingleton<FilteredBrokenLinkCache>();
        services.TryAddScoped<PatternPreviewService>();

        // Acknowledge, exports and the host query (spec §6.4, §6.5, §11.27).
        services.TryAddSingleton<IAcknowledgementStore, DdsAcknowledgementStore>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExportFormat, CsvExportFormat>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExportFormat, XlsxExportFormat>());
        services.TryAddScoped<ILinkStatusQuery, LinkStatusQuery>();
        services.Intercept<IContentSoftLinkStatusService>((provider, inner) => new ExcludingSoftLinkStatusService(
            inner,
            provider.GetRequiredService<ExcludePatternMatcher>(),
            provider.GetRequiredService<FilteredBrokenLinkCache>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<ExcludingSoftLinkStatusService>>()));

        // The menu provider is found by Optimizely's [MenuProvider] scanning; the controllers by MVC's
        // application-part discovery of referenced assemblies.
        return services;
    }

    /// <summary>Adds a custom report column resolved from DI (spec §6.2.2).</summary>
    public static IServiceCollection AddLinkStatusColumn<TColumn>(this IServiceCollection services)
        where TColumn : class, ILinkStatusColumn
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ILinkStatusColumn, TColumn>());
        return services;
    }

    private sealed class LinkStatusMarker;

    private sealed class ConfigureAccessPolicy(IOptions<LinkStatusOptions> options) : IConfigureOptions<AuthorizationOptions>
    {
        public void Configure(AuthorizationOptions authorization)
        {
            authorization.AddPolicy(LinkStatusRoutes.AccessPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(options.Value.AllowedRoles));

            // Pattern editing (spec §11.25) — checked on every POST, not just hidden in the UI.
            authorization.AddPolicy(LinkStatusRoutes.PatternEditorPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(options.Value.AllowedRoles)
                .RequireRole(options.Value.PatternEditorRoles));
        }
    }
}
