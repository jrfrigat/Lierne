using Flare.Abstractions;
using Flare.Abstractions.Tokens;
using Flare.Extensions;
using Flare.Theme.VisualStudio;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Lierne.Components.Tests;

/// <summary>Tests that the host registration composes Flare, the themes and Lierne in one call.</summary>
public sealed class LierneHostRegistrationTests
{
    [Fact]
    public async Task AddLierneRegistersFlareThemesAndDefaults()
    {
        var theme = new VisualStudioTheme();
        var services = CreateServices();
        services.AddLierne(options =>
        {
            options.AddPlugin<RegistrationPlugin>();
            options.AddTheme(theme);
            options.DefaultTheme = theme;
            options.DefaultPaletteId = VisualStudioPalettes.BlueId;
            options.DefaultMode = ThemeMode.Dark;
        });
        await using var provider = services.BuildServiceProvider();

        var themes = provider.GetRequiredService<IThemeService>();

        Assert.Contains(themes.Themes, candidate => candidate.Id == theme.Id);
        Assert.Equal(theme.Id, themes.CurrentTheme.Id);
        Assert.Equal(VisualStudioPalettes.BlueId, themes.CurrentPalette.Id);
        Assert.Equal(ThemeMode.Dark, themes.Mode);
        Assert.NotNull(provider.GetService<ILierneCommandService>());
    }

    [Fact]
    public async Task AddLierneKeepsAnExistingFlareRegistration()
    {
        var theme = new VisualStudioTheme();
        var services = CreateServices();
        services.AddFlare(options => options.DefaultTheme = theme);
        services.AddLierne(options => options.AddPlugin<RegistrationPlugin>());
        await using var provider = services.BuildServiceProvider();

        Assert.Equal(theme.Id, provider.GetRequiredService<IThemeService>().CurrentTheme.Id);
    }

    [Fact]
    public void AddLierneRejectsFlareOptionsWhenFlareIsAlreadyRegistered()
    {
        var services = CreateServices();
        services.AddFlare(options => options.DefaultTheme = new VisualStudioTheme());

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddLierne(options => options.DefaultTheme = new VisualStudioTheme()));

        Assert.Contains("AddFlare", exception.Message, StringComparison.Ordinal);
    }

    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IFlareLocalization>(new TestLocalization());
        services.AddSingleton<Microsoft.JSInterop.IJSRuntime>(new ModuleJsRuntime());
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        return services;
    }

    private sealed class RegistrationPlugin : ILiernePlugin
    {
        public PluginId Id { get; } = new("tests.registration");
        public StringKey DisplayName => StringKey.Literal("Registration");
        public IReadOnlyList<PluginId> DependsOn => [];

        public void Configure(ILiernePluginBuilder builder)
        {
        }
    }
}
