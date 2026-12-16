using Microsoft.Extensions.DependencyInjection;

namespace Lierne;

internal static class LierneHostSettingsReset
{
    internal static void Register(ILiernePluginBuilder builder)
    {
        builder.AddSettingsResetSection(new SettingsResetSectionDescriptor(
            LierneHostPlugin.PluginSettingsResetSection,
            LierneHostPlugin.Key("resetPluginSettings"),
            10,
            ResetPluginSettingsAsync));
        builder.AddSettingsResetSection(new SettingsResetSectionDescriptor(
            LierneHostPlugin.ShortcutsResetSection,
            LierneHostPlugin.Key("resetShortcuts"),
            20,
            ResetShortcutsAsync));
        builder.AddSettingsResetSection(new SettingsResetSectionDescriptor(
            LierneHostPlugin.ToolWindowResetSection,
            LierneHostPlugin.Key("resetToolWindows"),
            30,
            ResetToolWindows));
    }

    private static async ValueTask<LierneResult> ResetPluginSettingsAsync(
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var catalog = services.GetRequiredService<LiernePluginCatalog>();
        var settings = services.GetRequiredService<ISettingsStore>();
        foreach (var descriptor in catalog.Settings)
        {
            var result = settings.Set(descriptor.Key, descriptor.DefaultValue);
            if (!result.Success)
            {
                return result;
            }
        }

        if (services.GetService<LierneStatePersistence>() is { } persistence)
        {
            await persistence.SavePreferencesAsync(cancellationToken).ConfigureAwait(false);
        }

        return LierneResult.Ok;
    }

    private static async ValueTask<LierneResult> ResetShortcutsAsync(
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var shortcuts = services.GetRequiredService<ILierneShortcutService>();
        var result = shortcuts.ApplyOverrides(null);
        if (!result.Success)
        {
            return result;
        }

        if (services.GetService<LierneStatePersistence>() is { } persistence)
        {
            await persistence.SavePreferencesAsync(cancellationToken).ConfigureAwait(false);
        }

        return LierneResult.Ok;
    }

    private static ValueTask<LierneResult> ResetToolWindows(IServiceProvider services, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var catalog = services.GetRequiredService<LiernePluginCatalog>();
        var windows = services.GetRequiredService<ILierneToolWindowService>();
        foreach (var descriptor in catalog.ToolWindows)
        {
            if (windows.IsVisible(descriptor.Id) == descriptor.DefaultVisible)
            {
                continue;
            }

            _ = descriptor.DefaultVisible
                ? windows.Show(descriptor.Id)
                : windows.Hide(descriptor.Id);
        }

        return ValueTask.FromResult(LierneResult.Ok);
    }
}
