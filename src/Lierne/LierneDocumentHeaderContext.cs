namespace Lierne;

/// <summary>Provides the current document, its localized title and tab state to a tab header template.</summary>
/// <param name="Document">The document whose tab is being rendered.</param>
/// <param name="Title">The document title in the current UI culture.</param>
public readonly record struct LierneDocumentHeaderContext(LierneDocumentInstance Document, string Title)
{
    /// <summary>Gets whether the document tab is selected in its dock group.</summary>
    public bool IsActive { get; init; }

    /// <summary>Gets whether the document is pinned.</summary>
    public bool IsPinned { get; init; }
}
