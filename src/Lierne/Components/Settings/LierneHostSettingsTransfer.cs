using System.Text.Json;
using System.Text.Json.Nodes;
using Flare.Abstractions;
using Flare.Abstractions.Tokens;
using Microsoft.Extensions.DependencyInjection;

namespace Lierne;

internal static class LierneHostSettingsTransfer
{
    internal static void Register(ILiernePluginBuilder builder)
    {
        builder.AddSettingsTransfer(new SettingsTransferDescriptor(
            "lattice.shortcuts",
            LierneHostPlugin.Key("transferShortcuts"),
            CaptureShortcuts,
            ApplyShortcuts)
        {
            ImportAsync = ApplyAndSaveShortcutsAsync
        });
        builder.AddSettingsTransfer(new SettingsTransferDescriptor(
            "lattice.theme",
            LierneHostPlugin.Key("themes"),
            _ => null,
            (_, _) => LierneResult.Fail("lattice.settings.async_required", "Use asynchronous transfer to import the theme."))
        {
            ExportAsync = (services, _) => ValueTask.FromResult<JsonNode?>(CaptureTheme(services)),
            ImportAsync = ApplyThemeAsync
        });
    }

    private static JsonNode? CaptureShortcuts(IServiceProvider services)
    {
        var shortcuts = services.GetRequiredService<ILierneShortcutService>();
        return JsonSerializer.SerializeToNode(shortcuts.Bindings
            .Where(binding => !string.Equals(binding.DefaultShortcut, binding.EffectiveShortcut, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(binding => binding.Command.Value, binding => binding.EffectiveShortcut ?? string.Empty, StringComparer.Ordinal));
    }

    private static LierneResult ApplyShortcuts(IServiceProvider services, JsonNode? value)
    {
        if (value is not JsonObject section)
        {
            return LierneResult.Fail("lattice.settings.invalid_value", "Expected an object with shortcut overrides.");
        }

        var shortcuts = services.GetRequiredService<ILierneShortcutService>();
        var overrides = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var binding in shortcuts.Bindings)
        {
            var id = binding.Command.Value;
            if (!section.TryGetPropertyValue(id, out var field))
            {
                overrides.Add(id, binding.DefaultShortcut ?? string.Empty);
            }
            else if (field is JsonValue shortcut && shortcut.TryGetValue<string>(out var gesture))
            {
                overrides.Add(id, gesture);
            }
            else
            {
                return LierneResult.Fail("lattice.settings.invalid_value", $"Expected a shortcut string for '{id}'.");
            }
        }

        return shortcuts.ApplyOverrides(overrides);
    }

    private static async ValueTask<LierneResult> ApplyAndSaveShortcutsAsync(
        IServiceProvider services, JsonNode? value, CancellationToken token)
    {
        var result = ApplyShortcuts(services, value);
        if (result.Success && services.GetService<LierneStatePersistence>() is { } persistence)
        {
            await persistence.SavePreferencesAsync(token);
        }

        return result;
    }

    private static JsonObject? CaptureTheme(IServiceProvider services)
    {
        var themes = services.GetService<IThemeService>();
        return themes is null ? null : new JsonObject
        {
            ["theme"] = themes.CurrentTheme.Id,
            ["palette"] = themes.CurrentPalette.Id,
            ["mode"] = themes.Mode.ToString().ToLowerInvariant()
        };
    }

    private static async ValueTask<LierneResult> ApplyThemeAsync(
        IServiceProvider services, JsonNode? value, CancellationToken token)
    {
        if (value is not JsonObject theme ||
            ReadString(theme["theme"]) is not { } themeId ||
            ReadString(theme["palette"]) is not { } paletteId ||
            !TryReadMode(ReadString(theme["mode"]), out var mode))
        {
            return LierneResult.Fail("lattice.settings.invalid_value", "Expected a theme, palette and light, dark or auto mode.");
        }

        var themes = services.GetService<IThemeService>();
        if (themes is null ||
            !themes.Themes.Any(candidate => candidate.Id == themeId) ||
            !themes.Palettes.Any(candidate => candidate.Id == paletteId))
        {
            return LierneResult.Fail("lattice.settings.invalid_value", "The theme or palette in the file is not installed.");
        }

        token.ThrowIfCancellationRequested();
        if (themes.CurrentTheme.Id != themeId)
        {
            await themes.SetThemeAsync(themeId);
        }
        if (themes.CurrentPalette.Id != paletteId)
        {
            await themes.SetPaletteAsync(paletteId);
        }
        if (themes.Mode != mode)
        {
            await themes.SetModeAsync(mode);
        }

        return LierneResult.Ok;
    }

    private static string? ReadString(JsonNode? value) =>
        value is JsonValue json && json.TryGetValue<string>(out var text) ? text : null;

    private static bool TryReadMode(string? value, out ThemeMode mode)
    {
        mode = value switch
        {
            "light" => ThemeMode.Light,
            "dark" => ThemeMode.Dark,
            _ => ThemeMode.Auto
        };
        return value is "light" or "dark" or "auto";
    }
}
