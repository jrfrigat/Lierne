using Flare.Abstractions;
using Flare.Components.IDE;
using Flare.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Lierne;

/// <summary>Registers Lierne together with Flare, the host themes and the application plugins.</summary>
public static class LierneHostServiceCollectionExtensions
{
    /// <summary>
    /// Adds Lierne, registers Flare when the application has not registered it yet, registers the
    /// supplied themes and composes the application plugins.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the plugins, themes and Flare options.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="InvalidOperationException">
    /// Flare is already registered and the configuration also sets Flare options; configure those in
    /// the application's own <c>AddFlare</c> call instead.
    /// </exception>
    /// <exception cref="LierneCompositionException">
    /// The plugin composition has errors; the exception lists every diagnostic.
    /// </exception>
    public static IServiceCollection AddLierne(
        this IServiceCollection services,
        Action<LierneHostOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new LierneHostOptions();
        configure(options);

        var flareRegistered = services.Any(descriptor => descriptor.ServiceType == typeof(IThemeService));
        var flareOptionsSet =
            options.DefaultTheme is not null ||
            options.DefaultPaletteId is not null ||
            options.DefaultMode is not null ||
            options.ConfigureFlare is not null;
        if (flareRegistered)
        {
            if (flareOptionsSet)
            {
                throw new InvalidOperationException(
                    "Flare is already registered. Configure DefaultTheme, DefaultPaletteId, DefaultMode " +
                    "and other Flare options in the application's AddFlare call; keep AddLierne for " +
                    "plugins and themes.");
            }
        }
        else
        {
            services.AddFlare(flare =>
            {
                if (options.DefaultTheme is { } defaultTheme)
                {
                    flare.DefaultTheme = defaultTheme;
                }

                if (options.DefaultPaletteId is { Length: > 0 } defaultPaletteId)
                {
                    flare.DefaultPaletteId = defaultPaletteId;
                }

                if (options.DefaultMode is { } defaultMode)
                {
                    flare.DefaultMode = defaultMode;
                }

                options.ConfigureFlare?.Invoke(flare);
            });
        }

        foreach (var theme in options.Themes)
        {
            services.AddFlareTheme(theme);
        }

        services.AddFlareIde();
        services.AddLierneComponents();
        services.AddLierneCore(options);
        return services;
    }
}
