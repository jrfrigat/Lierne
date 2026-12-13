using Microsoft.AspNetCore.Components;

namespace Lierne;

/// <summary>Renders a document body or the selected view contributed for its document type.</summary>
public partial class LierneDocumentHost : IDisposable
{
    private LierneDocumentService? _detailedService;
    private bool _disposed;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Documents is LierneDocumentService service)
        {
            _detailedService = service;
            service.DocumentChanged += OnDocumentChanged;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        if (_detailedService is not null)
        {
            _detailedService.DocumentChanged -= OnDocumentChanged;
            _detailedService = null;
        }
    }

    private void OnDocumentChanged(LierneDocumentChange change, string? tabDocumentId)
    {
        if (_disposed || (change & LierneDocumentChange.Content) == 0 ||
            (tabDocumentId is not null && !string.Equals(tabDocumentId, DocumentId, StringComparison.Ordinal)))
        {
            return;
        }

        _ = InvokeAsync(() =>
        {
            if (_disposed)
            {
                return;
            }

            _renderedDocument = null;
            _documentParameters = null;
            _viewParameters.Clear();
            StateHasChanged();
        });
    }
}
