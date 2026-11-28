using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace Lierne;

internal static class LierneBuiltInSettingsTransfer
{
    internal static IEnumerable<SettingsTransferDescriptor> DeclaredSettings(LiernePluginCatalog catalog)
    {
        var pages = catalog.SettingsPages.ToDictionary(page => page.Id);
        foreach (var group in catalog.Settings.GroupBy(setting => setting.Page))
        {
            var settings = group.ToArray();
            var section = group.Key is { } id ? $"lattice.values.{id.Value}" : "lattice.values";
            var title = group.Key is { } pageId && pages.TryGetValue(pageId, out var page)
                ? page.Title
                : new StringKey("lattice", "transferPluginSettings");
            yield return new SettingsTransferDescriptor(
                section,
                title,
                services => Capture(services, settings),
                (services, value) => Apply(services, settings, value))
            {
                ImportAsync = (services, value, token) => ApplyAndSaveAsync(services, settings, value, token)
            };
        }
    }

    private static JsonObject Capture(IServiceProvider services, IReadOnlyList<SettingDescriptor> descriptors)
    {
        var store = services.GetRequiredService<ISettingsStore>();
        var section = new JsonObject();
        foreach (var descriptor in descriptors)
        {
            section[descriptor.Key.Value] = JsonSerializer.SerializeToNode(store.GetValue(descriptor.Key));
        }

        return section;
    }

    private static LierneResult Apply(IServiceProvider services, IReadOnlyList<SettingDescriptor> descriptors, JsonNode? value)
    {
        if (value is not JsonObject section)
        {
            return LierneResult.Fail("lattice.settings.invalid_value", "Expected an object with setting values.");
        }

        var values = new List<(SettingsKey Key, object? Value)>();
        foreach (var descriptor in descriptors)
        {
            if (!section.TryGetPropertyValue(descriptor.Key.Value, out var field))
            {
                continue;
            }

            if (!LierneStatePersistence.TryReadSetting(descriptor.Kind, JsonSerializer.SerializeToElement(field), out var typed))
            {
                return LierneResult.Fail("lattice.settings.invalid_value", $"The setting '{descriptor.Key}' expects a {descriptor.Kind} value.");
            }

            if (!LierneSettingsStore.IsValid(descriptor, typed, out var error))
            {
                return LierneResult.Fail("lattice.settings.invalid_value", error);
            }

            values.Add((descriptor.Key, typed));
        }

        var store = services.GetRequiredService<ISettingsStore>();
        foreach (var entry in values)
        {
            var result = store.Set(entry.Key, entry.Value);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage ?? result.ErrorCode);
            }
        }

        return LierneResult.Ok;
    }

    private static async ValueTask<LierneResult> ApplyAndSaveAsync(
        IServiceProvider services,
        IReadOnlyList<SettingDescriptor> descriptors,
        JsonNode? value,
        CancellationToken token)
    {
        var result = Apply(services, descriptors, value);
        if (result.Success && services.GetService<LierneStatePersistence>() is { } persistence)
        {
            await persistence.SavePreferencesAsync(token);
        }

        return result;
    }
}
