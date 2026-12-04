namespace Lierne;

/// <summary>
/// Carries one document view group and its available views to a host tab-strip template. The host
/// can render its own add-view affordance and open a view through <see cref="Open"/>.
/// </summary>
public sealed class LierneDocumentViewGroupContext
{
    private readonly ILierneDocumentService _documents;

    /// <summary>Creates the group context.</summary>
    /// <param name="document">The document instance the group belongs to.</param>
    /// <param name="group">The resolved view group.</param>
    /// <param name="availableViews">The views offered by the group's add-view affordance.</param>
    /// <param name="documents">The document service used to open a view.</param>
    public LierneDocumentViewGroupContext(
        LierneDocumentInstance document,
        LierneDocumentViewGroup group,
        IReadOnlyList<DocumentViewDescriptor> availableViews,
        ILierneDocumentService documents)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(availableViews);
        ArgumentNullException.ThrowIfNull(documents);
        Document = document;
        Group = group;
        AvailableViews = availableViews;
        _documents = documents;
    }

    /// <summary>Gets the document instance.</summary>
    public LierneDocumentInstance Document { get; }

    /// <summary>Gets the view group.</summary>
    public LierneDocumentViewGroup Group { get; }

    /// <summary>Gets the views that are not currently visible in the group.</summary>
    public IReadOnlyList<DocumentViewDescriptor> AvailableViews { get; }

    /// <summary>Opens or activates a view in the group.</summary>
    /// <param name="view">The view to open.</param>
    /// <returns>The document service result.</returns>
    public LierneResult Open(DocumentViewId view) =>
        _documents.SetGroupSelectedView(Document.Id, Group.Index, view);
}
