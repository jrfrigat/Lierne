using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Lierne;

/// <summary>Restores and saves the preferences and workspace of one Lierne scope.</summary>
public sealed class LierneStatePersistence(
    LiernePluginCatalog catalog,
    ISettingsStore settings,
    ILierneShortcutService shortcuts,
    ILierneDocumentService documents,
    ILierneToolWindowService tools,
    ILierneStateStorage? storage = null,
    IEnumerable<LierneStateMigration>? migrations = null)
{
    private const int Version = 1;
    private const int WorkspaceSaveDelayMilliseconds = 250;
    private const int PreferencesSaveDelayMilliseconds = 250;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SemaphoreSlim _writes = new(1);
    private readonly Lock _workspaceQueue = new();
    private readonly Lock _preferencesQueue = new();
    private readonly Lock _payloadCacheLock = new();
    private readonly Dictionary<string, CachedPayload> _payloadCache = new(StringComparer.Ordinal);
    private readonly Dictionary<DocumentTypeId, DocumentDescriptor> _persistentTypes =
        catalog.Documents.Where(type => type.Persistent).ToDictionary(type => type.Id);
    private readonly IReadOnlyDictionary<DocumentTypeId, IReadOnlyDictionary<DocumentViewId, DocumentViewDescriptor>>
        _viewsByType = catalog.DocumentViews
            .GroupBy(view => view.DocumentType)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyDictionary<DocumentViewId, DocumentViewDescriptor>)group
                    .ToDictionary(view => view.Id));
    private readonly IReadOnlyDictionary<DocumentTypeId, LierneDocumentViewLayout> _layoutsByType =
        catalog.Documents
            .GroupBy(type => type.Id)
            .ToDictionary(
                group => group.Key,
                group => LierneDocumentViewLayoutResolver.Resolve(
                    group.First().ViewLayout,
                    catalog.ViewsFor(group.Key)));
    private WorkspaceSave? _pendingWorkspace;
    private Task? _workspaceWrites;
    private TaskCompletionSource<bool>? _workspaceFlush;
    private long _workspaceRevision;
    private Task? _preferencesWrites;
    private TaskCompletionSource<bool>? _preferencesFlush;
    private long _preferencesRevision;
    private bool _preferencesPending;
    private Action<Exception>? _preferencesError;
    private string? _lastPreferencesText;
    private bool _preferencesLoaded;
    private bool _workspaceLoaded;
    private LierneWorkspaceLayout? _layout;
    private PreferencesState? _storedPreferences;

    /// <summary>Gets whether the host registered storage for this scope.</summary>
    public bool IsEnabled => storage is not null;

    /// <summary>Applies supported saved settings and shortcut overrides before the host starts.</summary>
    public async Task RestorePreferencesAsync(CancellationToken cancellationToken = default)
    {
        if (storage is null || _preferencesLoaded)
        {
            return;
        }

        var text = await storage.ReadAsync(LierneStateSection.Preferences, cancellationToken);
        if (text is not null)
        {
            var snapshot = Read<PreferencesState>(LierneStateSection.Preferences, text);
            _storedPreferences = snapshot;
            foreach (var descriptor in catalog.Settings)
            {
                if (snapshot.Settings?.TryGetValue(descriptor.Key.Value, out var value) == true &&
                    TryReadSetting(descriptor.Kind, value, out var typed))
                {
                    settings.Set(descriptor.Key, typed);
                }
            }

            var known = shortcuts.Bindings.Select(binding => binding.Command.Value).ToHashSet(StringComparer.Ordinal);
            var overrides = snapshot.Shortcuts?.Where(pair => known.Contains(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value ?? string.Empty, StringComparer.Ordinal);
            shortcuts.ApplyOverrides(overrides);
        }

        _preferencesLoaded = true;
    }

    /// <summary>Applies the stored tool visibility and restores eligible documents into an empty session.</summary>
    /// <returns>The saved shell layout, when one exists.</returns>
    public async Task<LierneWorkspaceLayout?> RestoreWorkspaceAsync(CancellationToken cancellationToken = default)
    {
        if (storage is null || _workspaceLoaded)
        {
            return _layout;
        }

        var text = await storage.ReadAsync(LierneStateSection.Workspace, cancellationToken);
        if (text is not null)
        {
            var snapshot = Read<WorkspaceState>(LierneStateSection.Workspace, text);
            var visibility = new Dictionary<ToolWindowId, bool>();
            foreach (var tool in tools.ToolWindows)
            {
                if (snapshot.Tools?.TryGetValue(tool.Id.Value, out var visible) == true)
                {
                    visibility[tool.Id] = visible;
                }
            }

            if (tools is LierneToolWindowService toolService)
            {
                toolService.RestoreVisibility(visibility);
            }
            else
            {
                foreach (var (toolWindow, visible) in visibility)
                {
                    _ = visible ? tools.Show(toolWindow) : tools.Hide(toolWindow);
                }
            }

            _layout = snapshot.Layout;
            if (documents is LierneDocumentService service && service.Documents.Count == 0)
            {
                service.Restore(ReadDocuments(snapshot.Documents ?? []), snapshot.ActiveDocument);
            }
            else if (_layout is not null)
            {
                _layout = _layout with { Documents = [] };
            }
        }

        _workspaceLoaded = true;
        return _layout;
    }

    /// <summary>Enqueues the current preference overrides for storage after a successful load.</summary>
    public Task SavePreferencesAsync(CancellationToken cancellationToken = default) =>
        _preferencesLoaded ? WritePreferencesAsync(cancellationToken) : Task.CompletedTask;

    /// <summary>Queues the current preferences for storage after a quiet period.</summary>
    /// <param name="reportError">Receives a write failure.</param>
    internal void QueuePreferencesSave(Action<Exception> reportError)
    {
        if (!_preferencesLoaded)
        {
            return;
        }

        lock (_preferencesQueue)
        {
            _preferencesPending = true;
            _preferencesError = reportError;
            _preferencesRevision++;
            _preferencesWrites ??= WritePendingPreferencesAsync();
        }
    }

    private PreferencesState CapturePreferences()
    {
        // Keep keys contributed by plugins that are absent in this installation.
        var known = catalog.Settings.Select(setting => setting.Key.Value).ToHashSet(StringComparer.Ordinal);
        var values = _storedPreferences?.Settings?.Where(pair => !known.Contains(pair.Key))
            .ToDictionary(StringComparer.Ordinal) ?? new(StringComparer.Ordinal);
        foreach (var setting in catalog.Settings)
        {
            var value = settings.GetValue(setting.Key);
            if (!Equals(value, setting.DefaultValue))
            {
                values.Add(setting.Key.Value, JsonSerializer.SerializeToElement(value, Json));
            }
        }

        var knownCommands = shortcuts.Bindings.Select(binding => binding.Command.Value).ToHashSet(StringComparer.Ordinal);
        var overrides = _storedPreferences?.Shortcuts?.Where(pair => !knownCommands.Contains(pair.Key))
            .ToDictionary(StringComparer.Ordinal) ?? new(StringComparer.Ordinal);
        foreach (var binding in shortcuts.Bindings)
        {
            if (!string.Equals(binding.DefaultShortcut, binding.EffectiveShortcut, StringComparison.OrdinalIgnoreCase))
            {
                overrides.Add(binding.Command.Value, binding.EffectiveShortcut);
            }
        }

        return new PreferencesState(Version, values, overrides);
    }

    private async Task WritePreferencesAsync(CancellationToken cancellationToken)
    {
        await _writes.WaitAsync(cancellationToken);
        try
        {
            var text = JsonSerializer.Serialize(CapturePreferences(), Json);
            if (string.Equals(_lastPreferencesText, text, StringComparison.Ordinal))
            {
                return;
            }

            await storage!.WriteAsync(LierneStateSection.Preferences, text, cancellationToken);
            _lastPreferencesText = text;
        }
        finally
        {
            _writes.Release();
        }
    }

    private async Task WritePendingPreferencesAsync()
    {
        // Combine changes from the same renderer dispatch before measuring the quiet window.
        await Task.Yield();
        while (true)
        {
            long revision;
            Task? flush;
            lock (_preferencesQueue)
            {
                if (!_preferencesPending)
                {
                    _preferencesWrites = null;
                    _preferencesFlush?.TrySetResult(true);
                    _preferencesFlush = null;
                    return;
                }

                revision = _preferencesRevision;
                flush = _preferencesFlush?.Task;
            }

            if (flush is null || !flush.IsCompleted)
            {
                var quiet = Task.Delay(PreferencesSaveDelayMilliseconds);
                Task completed;
                if (flush is null)
                {
                    await quiet;
                    completed = quiet;
                }
                else
                {
                    completed = await Task.WhenAny(quiet, flush);
                }

                if (ReferenceEquals(completed, quiet))
                {
                    lock (_preferencesQueue)
                    {
                        if (_preferencesRevision != revision)
                        {
                            continue;
                        }
                    }
                }
            }

            Exception? failure = null;
            try
            {
                await WritePreferencesAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            Action<Exception>? report = null;
            lock (_preferencesQueue)
            {
                if (_preferencesRevision == revision)
                {
                    _preferencesPending = false;
                }

                if (failure is not null)
                {
                    report = _preferencesError;
                }
            }

            if (failure is not null)
            {
                report?.Invoke(failure);
            }
        }
    }

    /// <summary>Enqueues open persistent documents, tools, and the host layout after a successful load.</summary>
    public async Task SaveWorkspaceAsync(LierneWorkspaceLayout layout, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!_workspaceLoaded)
        {
            return;
        }

        var snapshot = CaptureWorkspace(layout);
        await WriteAsync(LierneStateSection.Workspace, snapshot, cancellationToken);
        MarkSaved(snapshot);
    }

    internal void QueueWorkspaceSave(Func<LierneWorkspaceLayout> getLayout, Action<Exception> reportError)
    {
        if (!_workspaceLoaded)
        {
            return;
        }

        lock (_workspaceQueue)
        {
            _pendingWorkspace = new WorkspaceSave(getLayout, reportError);
            _workspaceRevision++;
            _workspaceWrites ??= WritePendingWorkspacesAsync();
        }
    }

    private async Task WritePendingWorkspacesAsync()
    {
        // Combine changes from the same renderer dispatch before measuring the quiet window.
        await Task.Yield();
        while (true)
        {
            long revision;
            Task? flush;
            lock (_workspaceQueue)
            {
                if (_pendingWorkspace is null)
                {
                    _workspaceWrites = null;
                    _workspaceFlush?.TrySetResult(true);
                    _workspaceFlush = null;
                    return;
                }

                revision = _workspaceRevision;
                flush = _workspaceFlush?.Task;
            }

            // A document that keeps changing would otherwise capture and serialize the whole
            // workspace once per dispatcher turn. Wait for a quiet period instead, unless the host
            // asked to flush.
            if (flush is null || !flush.IsCompleted)
            {
                var quiet = Task.Delay(WorkspaceSaveDelayMilliseconds);
                Task completed;
                if (flush is null)
                {
                    await quiet;
                    completed = quiet;
                }
                else
                {
                    completed = await Task.WhenAny(quiet, flush);
                }

                if (ReferenceEquals(completed, quiet))
                {
                    lock (_workspaceQueue)
                    {
                        if (_workspaceRevision != revision)
                        {
                            continue;
                        }
                    }
                }
            }

            WorkspaceSave? request = null;
            Exception? failure = null;
            try
            {
                await _writes.WaitAsync();
                try
                {
                    lock (_workspaceQueue)
                    {
                        // Only this worker takes requests, so one is still pending after acquiring
                        // storage; changes queued while writing stay pending for the next pass.
                        request = _pendingWorkspace;
                        _pendingWorkspace = null;
                    }

                    if (request is { } pending)
                    {
                        var snapshot = CaptureWorkspace(pending.GetLayout());
                        var text = JsonSerializer.Serialize(snapshot, Json);
                        await storage!.WriteAsync(LierneStateSection.Workspace, text);
                        MarkSaved(snapshot);
                    }
                }
                finally
                {
                    _writes.Release();
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            if (failure is not null && request is { } failed)
            {
                failed.ReportError(failure);
            }
        }
    }

    /// <summary>Waits for the writes currently queued by this scope.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        Task? flushWait = null;
        Task? workspaceWrites;
        lock (_workspaceQueue)
        {
            workspaceWrites = _workspaceWrites;
            if (workspaceWrites is not null && _pendingWorkspace is not null)
            {
                _workspaceFlush ??= new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                flushWait = _workspaceFlush.Task;
            }
        }

        Task? preferencesFlush = null;
        Task? preferencesWrites;
        lock (_preferencesQueue)
        {
            preferencesWrites = _preferencesWrites;
            if (preferencesWrites is not null && _preferencesPending)
            {
                _preferencesFlush ??= new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                preferencesFlush = _preferencesFlush.Task;
            }
        }

        if (flushWait is not null)
        {
            await flushWait.WaitAsync(cancellationToken);
        }
        else if (workspaceWrites is not null)
        {
            await workspaceWrites.WaitAsync(cancellationToken);
        }

        if (preferencesFlush is not null)
        {
            await preferencesFlush.WaitAsync(cancellationToken);
        }
        else if (preferencesWrites is not null)
        {
            await preferencesWrites.WaitAsync(cancellationToken);
        }

        await _writes.WaitAsync(cancellationToken);
        _writes.Release();
    }

    private void MarkSaved(WorkspaceState state)
    {
        foreach (var document in state.Documents ?? Array.Empty<DocumentState>())
        {
            documents.MarkSaved(document.Id, document.Version);
        }
    }

    private WorkspaceState CaptureWorkspace(LierneWorkspaceLayout layout)
    {
        _layout = layout;
        var openDocuments = documents.Documents;
        var savedDocuments = new List<DocumentState>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < openDocuments.Count; index++)
        {
            var document = openDocuments[index];
            if (!_persistentTypes.TryGetValue(document.TypeId, out var type) ||
                (type.StateCodec is null && document.Payload is not null))
            {
                continue;
            }

            var viewStates = new List<DocumentViewState>();
            if (document.ViewStates is { Count: > 0 } states &&
                _viewsByType.TryGetValue(document.TypeId, out var views))
            {
                foreach (var (viewId, state) in states)
                {
                    if (views.TryGetValue(viewId, out var view) && view.StateCodec is { } codec)
                    {
                        viewStates.Add(new DocumentViewState(
                            viewId.Value, codec.Version, codec.Write(state)));
                    }
                }
            }

            var groupSelectedViews = new Dictionary<string, string>(StringComparer.Ordinal);
            var splitFractions = new Dictionary<string, double>(StringComparer.Ordinal);
            if (_layoutsByType.TryGetValue(document.TypeId, out var viewLayout))
            {
                if (document.GroupSelectedViews is { Count: > 0 } selections)
                {
                    foreach (var (groupIndex, viewId) in selections)
                    {
                        if (groupIndex >= 0 && groupIndex < viewLayout.Groups.Count &&
                            viewLayout.Groups[groupIndex].Contains(viewId))
                        {
                            groupSelectedViews[groupIndex.ToString(CultureInfo.InvariantCulture)] =
                                viewId.Value;
                        }
                    }
                }

                if (document.SplitFractions is { Count: > 0 } fractions)
                {
                    foreach (var (splitIndex, fraction) in fractions)
                    {
                        if (splitIndex >= 0 && splitIndex < viewLayout.Splits.Count &&
                            double.IsFinite(fraction))
                        {
                            splitFractions[splitIndex.ToString(CultureInfo.InvariantCulture)] =
                                Math.Round(
                                    Math.Clamp(
                                        fraction,
                                        DocumentViewSplitLayout.MinimumFraction,
                                        DocumentViewSplitLayout.MaximumFraction),
                                    4);
                        }
                    }
                }
            }

            savedDocuments.Add(new DocumentState(
                document.Id, document.TypeId.Value, document.Title.Namespace, document.Title.Name,
                document.Location, document.IconKey, document.IconColor, type.StateCodec?.Version ?? 0,
                PayloadJson(document, type), document.Key?.Value, document.Version,
                document.SelectedView?.Value, document.Preview, document.Pinned,
                viewStates.Count == 0 ? null : viewStates,
                groupSelectedViews.Count == 0 ? null : groupSelectedViews,
                splitFractions.Count == 0 ? null : splitFractions));
            ids.Add(document.Id);
        }

        PrunePayloadCache(ids);
        var selection = new Dictionary<LierneDockLocation, string?>(layout.Documents.Count);
        foreach (var (location, id) in layout.Documents)
        {
            if (id is null || ids.Contains(id))
            {
                selection.Add(location, id);
            }
        }

        var active = documents.Active?.Id;
        return new WorkspaceState(
            Version,
            savedDocuments,
            active is not null && ids.Contains(active) ? active : null,
            tools.ToolWindows.ToDictionary(tool => tool.Id.Value, tool => tool.Visible, StringComparer.Ordinal),
            layout with { Documents = selection });
    }

    // A capture happens on every accepted layout change and on every debounced content save. The
    // payload only changes when the document version changes, so reuse its JSON instead of asking
    // the codec to rewrite a payload almost every time.
    private JsonElement? PayloadJson(LierneDocumentInstance document, DocumentDescriptor type)
    {
        if (type.StateCodec is not { } codec)
        {
            return null;
        }

        lock (_payloadCacheLock)
        {
            if (_payloadCache.TryGetValue(document.Id, out var cached) && cached.Version == document.Version)
            {
                return cached.Payload;
            }

            var payload = codec.Write(document.Payload);
            _payloadCache[document.Id] = new CachedPayload(document.Version, payload);
            return payload;
        }
    }

    private void PrunePayloadCache(HashSet<string> savedIds)
    {
        lock (_payloadCacheLock)
        {
            if (_payloadCache.Count == 0)
            {
                return;
            }

            List<string>? stale = null;
            foreach (var id in _payloadCache.Keys)
            {
                if (!savedIds.Contains(id))
                {
                    (stale ??= []).Add(id);
                }
            }

            if (stale is not null)
            {
                foreach (var id in stale)
                {
                    _payloadCache.Remove(id);
                }
            }
        }
    }

    private List<LierneDocumentInstance> ReadDocuments(IReadOnlyList<DocumentState> saved)
    {
        var restored = new List<LierneDocumentInstance>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in saved)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Type) ||
                string.IsNullOrWhiteSpace(entry.TitleNamespace) || string.IsNullOrWhiteSpace(entry.TitleName) ||
                !Enum.IsDefined(entry.Location) || !LierneDocumentService.TryReadSequence(entry.Id, out _) ||
                !_persistentTypes.TryGetValue(new DocumentTypeId(entry.Type), out var type) || !ids.Add(entry.Id))
            {
                continue;
            }

            object? payload = null;
            if (entry.PayloadVersion != 0)
            {
                // A JSON-null codec value is deserialized as a nullable JsonElement with no value.
                if (entry.PayloadVersion < 1 || type.StateCodec is not { } codec)
                {
                    continue;
                }

                try
                {
                    payload = codec.Read(entry.PayloadVersion, entry.Payload ?? JsonSerializer.SerializeToElement<object?>(null));
                }
                catch (Exception exception)
                {
                    Trace.TraceWarning("Could not restore Lierne document {0} of type {1}: {2}",
                        entry.Id, entry.Type, exception.GetType().Name);
                    continue;
                }
            }

            DocumentKey? key = string.IsNullOrWhiteSpace(entry.Key)
                ? null
                : new DocumentKey(entry.Key!);
            var layout = _layoutsByType.TryGetValue(type.Id, out var resolvedLayout)
                ? resolvedLayout
                : LierneDocumentViewLayoutResolver.Resolve(type.ViewLayout, catalog.ViewsFor(type.Id));
            DocumentViewId? selectedView = null;
            Dictionary<DocumentViewId, object?>? viewStates = null;
            if (_viewsByType.TryGetValue(type.Id, out var views))
            {
                if (!string.IsNullOrWhiteSpace(entry.SelectedView) &&
                    views.ContainsKey(new DocumentViewId(entry.SelectedView!)))
                {
                    selectedView = new DocumentViewId(entry.SelectedView!);
                }

                if (entry.ViewStates is { Count: > 0 } savedViews)
                {
                    foreach (var savedView in savedViews)
                    {
                        if (savedView is null || string.IsNullOrWhiteSpace(savedView.View) ||
                            !views.TryGetValue(new DocumentViewId(savedView.View), out var view) ||
                            view.StateCodec is not { } codec ||
                            savedView.Version < 1)
                        {
                            continue;
                        }

                        try
                        {
                            var state = codec.Read(
                                savedView.Version,
                                savedView.State ?? JsonSerializer.SerializeToElement<object?>(null));
                            viewStates ??= new Dictionary<DocumentViewId, object?>();
                            viewStates[view.Id] = state;
                        }
                        catch (Exception exception)
                        {
                            Trace.TraceWarning(
                                "Could not restore Lierne view {0} of document {1}: {2}",
                                savedView.View,
                                entry.Id,
                                exception.GetType().Name);
                        }
                    }
                }
            }

            Dictionary<int, DocumentViewId>? groupSelectedViews = null;
            if (entry.GroupSelectedViews is { Count: > 0 } savedGroups)
            {
                foreach (var (group, view) in savedGroups)
                {
                    if (!int.TryParse(group, NumberStyles.Integer, CultureInfo.InvariantCulture, out var groupIndex) ||
                        groupIndex < 0 || groupIndex >= layout.Groups.Count ||
                        string.IsNullOrWhiteSpace(view))
                    {
                        continue;
                    }

                    var viewId = new DocumentViewId(view);
                    if (layout.Groups[groupIndex].Contains(viewId))
                    {
                        groupSelectedViews ??= new Dictionary<int, DocumentViewId>();
                        groupSelectedViews[groupIndex] = viewId;
                    }
                }
            }

            Dictionary<int, double>? splitFractions = null;
            if (entry.SplitFractions is { Count: > 0 } savedFractions)
            {
                foreach (var (split, fraction) in savedFractions)
                {
                    if (!int.TryParse(split, NumberStyles.Integer, CultureInfo.InvariantCulture, out var splitIndex) ||
                        splitIndex < 0 || splitIndex >= layout.Splits.Count ||
                        !double.IsFinite(fraction))
                    {
                        continue;
                    }

                    splitFractions ??= new Dictionary<int, double>();
                    splitFractions[splitIndex] = Math.Round(
                        Math.Clamp(
                            fraction,
                            DocumentViewSplitLayout.MinimumFraction,
                            DocumentViewSplitLayout.MaximumFraction),
                        4);
                }
            }

            if (selectedView is { } activeView && layout.GroupFor(activeView) is { } activeGroup)
            {
                groupSelectedViews ??= new Dictionary<int, DocumentViewId>();
                groupSelectedViews[activeGroup.Index] = activeView;
            }

            restored.Add(new LierneDocumentInstance(
                entry.Id, type.Id, new StringKey(entry.TitleNamespace, entry.TitleName),
                payload, entry.Location, entry.IconKey, entry.IconColor,
                Key: key,
                SelectedView: selectedView,
                Preview: entry.Preview,
                Pinned: entry.Pinned,
                ViewStates: viewStates,
                GroupSelectedViews: groupSelectedViews,
                SplitFractions: splitFractions));
        }

        return restored;
    }

    internal static bool TryReadSetting(LierneSettingKind kind, JsonElement source, out object? value)
    {
        value = null;
        switch (source.ValueKind)
        {
            case JsonValueKind.Null:
                return true;
            case JsonValueKind.String when kind is LierneSettingKind.Text or LierneSettingKind.Select:
                value = source.GetString();
                return true;
            case JsonValueKind.True or JsonValueKind.False when kind == LierneSettingKind.Boolean:
                value = source.GetBoolean();
                return true;
            case JsonValueKind.Number when kind == LierneSettingKind.Integer && source.TryGetInt32(out var number):
                value = number;
                return true;
            default:
                return false;
        }
    }

    private T Read<T>(LierneStateSection section, string text) where T : class
    {
        using var document = JsonDocument.Parse(text);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("version", out var versionNode) ||
            versionNode.ValueKind != JsonValueKind.Number ||
            !versionNode.TryGetInt32(out var version) || version is < 0 or > Version)
        {
            throw new InvalidDataException("The Lierne state document version is unsupported.");
        }

        if (version == Version)
        {
            return document.RootElement.Deserialize<T>(Json)!;
        }

        var state = JsonNode.Parse(text)!.AsObject();
        while (version < Version)
        {
            var migration = migrations?.SingleOrDefault(candidate =>
                candidate.Section == section && candidate.FromVersion == version);
            if (migration is null)
            {
                throw new InvalidDataException($"No Lierne migration is registered for {section} version {version}.");
            }

            migration.Upgrade(state);
            state["version"] = ++version;
        }

        return state.Deserialize<T>(Json)!;
    }

    private async Task WriteAsync<T>(LierneStateSection section, T snapshot, CancellationToken cancellationToken)
    {
        await _writes.WaitAsync(cancellationToken);
        try
        {
            var text = JsonSerializer.Serialize(snapshot, Json);
            await storage!.WriteAsync(section, text, cancellationToken);
        }
        finally
        {
            _writes.Release();
        }
    }

    private sealed record PreferencesState(
        int Version, Dictionary<string, JsonElement>? Settings, Dictionary<string, string?>? Shortcuts);

    private sealed record WorkspaceState(
        int Version, IReadOnlyList<DocumentState>? Documents, string? ActiveDocument,
        Dictionary<string, bool>? Tools, LierneWorkspaceLayout? Layout);

    private sealed record DocumentState(
        string Id, string Type, string TitleNamespace, string TitleName, LierneDockLocation Location,
        string? IconKey, string? IconColor, int PayloadVersion, JsonElement? Payload,
        string? Key = null, long Version = 0, string? SelectedView = null,
        bool Preview = false, bool Pinned = false,
        IReadOnlyList<DocumentViewState?>? ViewStates = null,
        IReadOnlyDictionary<string, string>? GroupSelectedViews = null,
        IReadOnlyDictionary<string, double>? SplitFractions = null);

    private sealed record DocumentViewState(string View, int Version, JsonElement? State);

    private sealed record CachedPayload(long Version, JsonElement Payload);

    private readonly record struct WorkspaceSave(Func<LierneWorkspaceLayout> GetLayout, Action<Exception> ReportError);
}
