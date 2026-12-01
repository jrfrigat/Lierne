using Flare.Abstractions;
using Flare.Abstractions.Tokens;
using Flare.Extensions;

namespace Lierne;

/// <summary>Collects the plugins, themes and Flare options an application starts Lierne with.</summary>
/// <remarks>
/// The application supplies the theme instances it references; Lierne registers them with Flare and
/// keeps managing the selection among them. Lierne ships no theme of its own.
/// </remarks>
public sealed class LierneHostOptions : LierneOptions
{
    private readonly List<ITheme> _themes = [];

    /// <summary>Gets the themes to register with Flare in declaration order.</summary>
    public IReadOnlyList<ITheme> Themes => _themes;

    /// <summary>
    /// Gets or sets the default Flare theme. When null, Flare uses the first registered theme.
    /// </summary>
    public ITheme? DefaultTheme { get; set; }

    /// <summary>
    /// Gets or sets the default palette id. When null, the selected theme's default palette is used.
    /// </summary>
    public string? DefaultPaletteId { get; set; }

    /// <summary>
    /// Gets or sets the default light/dark mode. When null, Flare keeps its <c>Auto</c> default.
    /// </summary>
    public ThemeMode? DefaultMode { get; set; }

    /// <summary>
    /// Gets or sets an optional callback for Flare options that are not surfaced here. It runs after
    /// the values above are applied, so it can override them.
    /// </summary>
    public Action<FlareOptions>? ConfigureFlare { get; set; }

    /// <summary>Adds a theme instance to register with Flare.</summary>
    /// <param name="theme">The theme instance.</param>
    /// <returns>The same options instance.</returns>
    public LierneHostOptions AddTheme(ITheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _themes.Add(theme);
        return this;
    }

    /// <summary>Adds a theme by type to register with Flare.</summary>
    /// <typeparam name="TTheme">The theme type, which must have a public parameterless constructor.</typeparam>
    /// <returns>The same options instance.</returns>
    public LierneHostOptions AddTheme<TTheme>()
        where TTheme : ITheme, new() => AddTheme(new TTheme());

    /// <summary>Adds a plugin by type, keeping the host options for a fluent chain.</summary>
    /// <typeparam name="TPlugin">The plugin type, which must have a public parameterless constructor.</typeparam>
    /// <returns>The same options instance.</returns>
    public new LierneHostOptions AddPlugin<TPlugin>()
        where TPlugin : ILiernePlugin, new()
    {
        base.AddPlugin<TPlugin>();
        return this;
    }

    /// <summary>Adds a plugin instance, keeping the host options for a fluent chain.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <returns>The same options instance.</returns>
    public new LierneHostOptions AddPlugin(ILiernePlugin plugin)
    {
        base.AddPlugin(plugin);
        return this;
    }
}
