using Flare.Abstractions;
using Microsoft.AspNetCore.Components;

namespace Lierne;

/// <summary>
/// Shows a prepared <c>lattice.settings</c> document and applies the sections the user selects.
/// </summary>
/// <remarks>
/// The host supplies the document, so no file picker is needed. The import runs through
/// <see cref="LierneSettingsTransfer.Inspect"/> and <see cref="LierneSettingsTransfer.ImportAsync"/>,
/// which keeps the snapshots and the rollback of the settings engine.
/// </remarks>
public partial class LierneSettingsImportPanel
{
    private readonly HashSet<string> _selection = new(StringComparer.Ordinal);
    private SettingsTransferSectionInfo[] _sections = [];
    private string? _inspectedDocument;
    private bool _inspected;
    private bool _dismissed;
    private bool _busy;
    private bool _isError;
    private string? _message;

    [Inject] private LierneSettingsTransfer Transfer { get; set; } = default!;
    [Inject] private ILierneLocalizer Localizer { get; set; } = default!;
    [Inject] private IEnumerable<ILierneSettingsErrorHandler> ErrorHandlers { get; set; } = default!;
    [Inject] private IServiceProvider Services { get; set; } = default!;

    /// <summary>Gets or sets the prepared <c>lattice.settings</c> JSON document to import.</summary>
    [Parameter]
    public string? Document { get; set; }

    /// <summary>
    /// Gets or sets the optional name of the document's source, such as a file name or an exporter
    /// name, shown above the section list.
    /// </summary>
    [Parameter]
    public string? SourceName { get; set; }

    /// <summary>Raised after the selected sections were applied successfully.</summary>
    [Parameter]
    public EventCallback OnApplied { get; set; }

    /// <summary>Raised when the user cancels the import.</summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    private bool HasAvailableSections => _sections.Any(section => section.Title is not null);

    private bool AllSelected =>
        _selection.Count > 0 &&
        _sections.All(section => section.Title is null || _selection.Contains(section.Section));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.Equals(Document, _inspectedDocument, StringComparison.Ordinal))
        {
            return;
        }

        _inspectedDocument = Document;
        _dismissed = false;
        _busy = false;
        _inspected = false;
        _isError = false;
        _message = null;
        _sections = [];
        _selection.Clear();

        if (string.IsNullOrWhiteSpace(Document))
        {
            return;
        }

        var result = Transfer.Inspect(Document);
        if (!result.Success || result.Data is not { } sections)
        {
            ShowError(result.ErrorCode, result.ErrorMessage);
            return;
        }

        _sections = sections.ToArray();
        _inspected = true;
        SetAll(true);
    }

    private string Text(string name) => Localizer.Get(LierneHostPlugin.Key(name));

    private string LabelFor(SettingsTransferSectionInfo section) =>
        section.Title is { } title
            ? Localizer.Get(title)
            : string.Format(Text("transferUnavailable"), section.Section);

    private void SetAll(bool include)
    {
        _selection.Clear();
        if (!include)
        {
            return;
        }

        foreach (var section in _sections)
        {
            if (section.Title is not null)
            {
                _selection.Add(section.Section);
            }
        }
    }

    private void SetSelected(string section, bool include)
    {
        if (include)
        {
            _selection.Add(section);
        }
        else
        {
            _selection.Remove(section);
        }
    }

    private async Task ApplyAsync()
    {
        if (_busy || !_inspected || Document is not { } document || _selection.Count == 0)
        {
            return;
        }

        _busy = true;
        _isError = false;
        _message = null;
        try
        {
            var selection = new HashSet<string>(_selection, StringComparer.Ordinal);
            var result = await Transfer.ImportAsync(document, Services, selection);
            if (!result.Success)
            {
                ShowError(result.ErrorCode, result.ErrorMessage);
                return;
            }

            _isError = false;
            _message = Text("transferImported");
            await OnApplied.InvokeAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task CancelAsync()
    {
        if (_busy)
        {
            return;
        }

        _dismissed = true;
        _message = null;
        await OnCancelled.InvokeAsync();
    }

    private void ShowError(string? code, string? fallback)
    {
        _isError = true;
        _message = SettingsErrorPresentation.Report(
            ErrorHandlers, Localizer, "settings.import",
            code ?? "lattice.settings.import_failed", fallback);
    }
}
