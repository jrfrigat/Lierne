using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lierne;

/// <summary>Identifies a section present in an imported file and its local title, when supported.</summary>
/// <param name="Section">The stable section id stored in the file.</param>
/// <param name="Title">The title for an installed section, or null when the section is unavailable.</param>
public sealed record SettingsTransferSectionInfo(string Section, StringKey? Title);

/// <summary>Exports named settings sections and restores the selected sections from a file.</summary>
/// <remarks>
/// The lattice.settings version 1 envelope is shared by synchronous and asynchronous callers.
/// Import snapshots the selected sections so it can restore them if any selected section fails.
/// </remarks>
public sealed class LierneSettingsTransfer
{
    /// <summary>The value of the document format property.</summary>
    public const string FormatName = "lattice.settings";

    /// <summary>The document format version this host reads and writes.</summary>
    public const int FormatVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>Creates the transfer over the composed plugins and their declared settings.</summary>
    /// <param name="catalog">The composed plugin catalog.</param>
    public LierneSettingsTransfer(LiernePluginCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var declaredIds = catalog.SettingsTransfers.Select(section => section.Section).ToHashSet(StringComparer.Ordinal);
        Sections = catalog.SettingsTransfers
            .Concat(LierneBuiltInSettingsTransfer.DeclaredSettings(catalog)
                .Where(section => !declaredIds.Contains(section.Section)))
            .ToArray();
    }

    /// <summary>Gets the installed settings sections in transfer order.</summary>
    public IReadOnlyList<SettingsTransferDescriptor> Sections { get; }

    /// <summary>Builds a JSON document using the synchronous section handlers.</summary>
    /// <param name="services">The services supplying the section state.</param>
    /// <returns>The settings document or a failure.</returns>
    public LierneResult<string> Export(IServiceProvider services) =>
        ExportCoreAsync(services, null, false, default).GetAwaiter().GetResult();

    /// <summary>Builds a JSON document containing only the requested sections.</summary>
    /// <param name="services">The services supplying the section state.</param>
    /// <param name="selection">The selected section ids, or null to export every installed section.</param>
    /// <param name="cancellationToken">A token that cancels the export.</param>
    /// <returns>The settings document or a failure.</returns>
    public Task<LierneResult<string>> ExportAsync(
        IServiceProvider services,
        IReadOnlySet<string>? selection = null,
        CancellationToken cancellationToken = default) =>
        ExportCoreAsync(services, selection, true, cancellationToken);

    /// <summary>Reads the section names from a settings document without applying any settings.</summary>
    /// <param name="json">The document text.</param>
    /// <returns>The sections in file order, including unavailable sections, or a format failure.</returns>
    public LierneResult<IReadOnlyList<SettingsTransferSectionInfo>> Inspect(string json)
    {
        var parsed = ReadSections(json);
        if (!parsed.Success)
        {
            return LierneResult<IReadOnlyList<SettingsTransferSectionInfo>>.Fail(parsed.ErrorCode!, parsed.ErrorMessage!);
        }

        var titles = Sections.ToDictionary(section => section.Section, section => section.Title, StringComparer.Ordinal);
        return LierneResult<IReadOnlyList<SettingsTransferSectionInfo>>.Ok(parsed.Data.EnumerateObject()
            .Select(section => new SettingsTransferSectionInfo(
                section.Name,
                titles.TryGetValue(section.Name, out var title) ? title : null))
            .ToArray());
    }

    /// <summary>Validates and applies every section using the synchronous section handlers.</summary>
    /// <param name="json">The document text.</param>
    /// <param name="services">The services supplying the section state.</param>
    /// <returns>The outcome of the import.</returns>
    public LierneResult Import(string json, IServiceProvider services) =>
        ImportCoreAsync(json, services, null, false, default).GetAwaiter().GetResult();

    /// <summary>Validates and applies the selected sections, waiting for their persistence and any rollback.</summary>
    /// <param name="json">The document text.</param>
    /// <param name="services">The services supplying the section state.</param>
    /// <param name="selection">The selected ids, or null to require and import every section in the document.</param>
    /// <param name="cancellationToken">A token that cancels the import.</param>
    /// <returns>The outcome of the import.</returns>
    public Task<LierneResult> ImportAsync(
        string json,
        IServiceProvider services,
        IReadOnlySet<string>? selection = null,
        CancellationToken cancellationToken = default) =>
        ImportCoreAsync(json, services, selection, true, cancellationToken);

    private async Task<LierneResult<string>> ExportCoreAsync(
        IServiceProvider services,
        IReadOnlySet<string>? selection,
        bool useAsync,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var sections = new JsonObject();
        foreach (var descriptor in Sections)
        {
            if (selection is not null && !selection.Contains(descriptor.Section))
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await CaptureAsync(descriptor, services, useAsync, cancellationToken) is { } value)
                {
                    sections[descriptor.Section] = value.DeepClone();
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return LierneResult<string>.Fail(
                    "lattice.settings.export_failed",
                    $"The section '{descriptor.Section}' could not be exported: {exception.Message}");
            }
        }

        var document = new JsonObject
        {
            ["format"] = FormatName,
            ["version"] = FormatVersion,
            ["sections"] = sections
        };
        return LierneResult<string>.Ok(document.ToJsonString(SerializerOptions));
    }

    private async Task<LierneResult> ImportCoreAsync(
        string json,
        IServiceProvider services,
        IReadOnlySet<string>? selection,
        bool useAsync,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var parsed = ReadSections(json);
        if (!parsed.Success)
        {
            return LierneResult.Fail(parsed.ErrorCode!, parsed.ErrorMessage!);
        }

        var sections = parsed.Data;
        var selected = selection ?? sections.EnumerateObject().Select(section => section.Name).ToHashSet(StringComparer.Ordinal);
        var known = Sections.Select(section => section.Section).ToHashSet(StringComparer.Ordinal);
        foreach (var section in selected)
        {
            if (!known.Contains(section))
            {
                return LierneResult.Fail("lattice.settings.unknown_section", $"Section '{section}' is not declared by any plugin.");
            }

            if (!sections.TryGetProperty(section, out _))
            {
                return LierneResult.Fail("lattice.settings.missing_section", $"Section '{section}' is not in the settings document.");
            }
        }

        var imports = new List<SectionImport>();
        foreach (var descriptor in Sections)
        {
            if (!selected.Contains(descriptor.Section))
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var snapshot = await CaptureAsync(descriptor, services, useAsync, cancellationToken);
                imports.Add(new SectionImport(
                    descriptor,
                    JsonNode.Parse(sections.GetProperty(descriptor.Section).GetRawText()),
                    snapshot?.DeepClone()));
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return LierneResult.Fail(
                    "lattice.settings.snapshot_failed",
                    $"The section '{descriptor.Section}' could not be prepared for import: {exception.Message}");
            }
        }

        for (var index = 0; index < imports.Count; index++)
        {
            var entry = imports[index];
            LierneResult result;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                result = await ApplyAsync(entry.Descriptor, services, entry.Value, useAsync, cancellationToken);
            }
            catch (Exception exception)
            {
                // A thrown handler may have written before failing. Roll it back along with earlier sections.
                var failure = LierneResult.Fail(
                    "lattice.settings.import_failed",
                    $"The section '{entry.Descriptor.Section}' could not be imported: {exception.Message}");
                return await RestoreAsync(imports, index, services, useAsync, failure);
            }

            // A returned rejection guarantees that this section was not changed.
            if (!result.Success)
            {
                return await RestoreAsync(imports, index - 1, services, useAsync, result);
            }
        }

        return LierneResult.Ok;
    }

    private static async Task<LierneResult> RestoreAsync(
        IReadOnlyList<SectionImport> imports,
        int lastChanged,
        IServiceProvider services,
        bool useAsync,
        LierneResult failure)
    {
        var errors = new List<string>();
        for (var index = lastChanged; index >= 0; index--)
        {
            var entry = imports[index];
            try
            {
                var restored = await ApplyAsync(entry.Descriptor, services, entry.Snapshot, useAsync, CancellationToken.None);
                if (!restored.Success)
                {
                    errors.Add($"{entry.Descriptor.Section}: {restored.ErrorMessage ?? restored.ErrorCode}");
                }
            }
            catch (Exception exception)
            {
                errors.Add($"{entry.Descriptor.Section}: {exception.Message}");
            }
        }

        var message = failure.ErrorMessage ?? "The settings document could not be imported.";
        return errors.Count == 0
            ? LierneResult.Fail(failure.ErrorCode ?? "lattice.settings.import_failed", message)
            : LierneResult.Fail(
                "lattice.settings.rollback_failed",
                $"{message} The following sections could not be restored: {string.Join("; ", errors)}");
    }

    private static ValueTask<JsonNode?> CaptureAsync(
        SettingsTransferDescriptor descriptor, IServiceProvider services, bool useAsync, CancellationToken token) =>
        useAsync && descriptor.ExportAsync is { } capture
            ? capture(services, token)
            : new(descriptor.Export(services));

    private static ValueTask<LierneResult> ApplyAsync(
        SettingsTransferDescriptor descriptor, IServiceProvider services, JsonNode? value, bool useAsync, CancellationToken token) =>
        useAsync && descriptor.ImportAsync is { } apply
            ? apply(services, value, token)
            : new(descriptor.Import(services, value));

    private static LierneResult<JsonElement> ReadSections(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return LierneResult<JsonElement>.Fail("lattice.settings.empty", "The settings document is empty.");
        }

        JsonDocument parsed;
        try
        {
            parsed = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            return LierneResult<JsonElement>.Fail("lattice.settings.invalid_json", $"The settings document is not valid JSON: {exception.Message}");
        }

        using var input = parsed;
        var document = input.RootElement;
        if (document.ValueKind != JsonValueKind.Object)
        {
            return LierneResult<JsonElement>.Fail("lattice.settings.invalid_format", "The settings document is not a JSON object.");
        }

        if (FindDuplicateProperty(document) is { } property)
        {
            return LierneResult<JsonElement>.Fail("lattice.settings.duplicate_property", $"The settings document repeats the property '{property}'.");
        }

        if (!document.TryGetProperty("format", out var format) ||
            format.ValueKind != JsonValueKind.String ||
            !string.Equals(format.GetString(), FormatName, StringComparison.Ordinal))
        {
            return LierneResult<JsonElement>.Fail("lattice.settings.invalid_format", $"The settings document is not a '{FormatName}' document.");
        }

        if (!document.TryGetProperty("version", out var version) ||
            version.ValueKind != JsonValueKind.Number ||
            !version.TryGetInt32(out var versionNumber) || versionNumber != FormatVersion)
        {
            return LierneResult<JsonElement>.Fail(
                "lattice.settings.unsupported_version",
                $"The settings document version is not supported; this build reads version {FormatVersion}.");
        }

        if (!document.TryGetProperty("sections", out var sections) || sections.ValueKind != JsonValueKind.Object)
        {
            return LierneResult<JsonElement>.Fail("lattice.settings.missing_sections", "The settings document has no sections object.");
        }

        if (FindDuplicateProperty(sections) is { } duplicate)
        {
            return LierneResult<JsonElement>.Fail("lattice.settings.duplicate_section", $"The settings document repeats the section '{duplicate}'.");
        }

        return LierneResult<JsonElement>.Ok(sections.Clone());
    }

    private static string? FindDuplicateProperty(JsonElement element)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!names.Add(property.Name))
            {
                return property.Name;
            }
        }

        return null;
    }

    private sealed record SectionImport(SettingsTransferDescriptor Descriptor, JsonNode? Value, JsonNode? Snapshot);
}
