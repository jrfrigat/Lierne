using Flare.Components;
using Microsoft.AspNetCore.Components;

namespace Lierne;

/// <summary>Renders one node of a resolved document view layout.</summary>
public partial class LierneDocumentViewLayoutHost
{
    private static readonly StringKey AddViewLabel = new("lattice", "addDocumentView");
    [Inject]
    private ILierneDocumentService Documents { get; set; } = default!;

    [Inject]
    private ILierneCommandService Commands { get; set; } = default!;

    [Inject]
    private ILierneLocalizer Localizer { get; set; } = default!;

    [Inject]
    private LiernePluginCatalog Catalog { get; set; } = default!;

    [Inject]
    private ILierneIconResolver Icons { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>Gets or sets the document instance being rendered.</summary>
    [Parameter, EditorRequired]
    public LierneDocumentInstance Document { get; set; } = default!;

    /// <summary>Gets or sets the resolved layout that owns the node.</summary>
    [Parameter, EditorRequired]
    public LierneDocumentViewLayout Layout { get; set; } = default!;

    /// <summary>Gets or sets the node to render.</summary>
    [Parameter, EditorRequired]
    public LierneDocumentViewLayoutNode Node { get; set; } = default!;

    /// <summary>
    /// Gets or sets the host template for the trailing content of a tab strip. When set and the group
    /// has available views, the host renders its own add-view affordance; otherwise the default
    /// Lierne menu is used.
    /// </summary>
    [Parameter]
    public RenderFragment<LierneDocumentViewGroupContext>? TabsEnd { get; set; }

    private LierneDocumentViewGroup? Group(int index) =>
        index >= 0 && index < Layout.Groups.Count ? Layout.Groups[index] : null;

    private LierneDocumentViewSplit? Split(int index) =>
        index >= 0 && index < Layout.Splits.Count ? Layout.Splits[index] : null;

    private static TabsPlacement ToTabsPlacement(DocumentViewTabPlacement placement) => placement switch
    {
        DocumentViewTabPlacement.Bottom => TabsPlacement.Bottom,
        DocumentViewTabPlacement.Left => TabsPlacement.Left,
        DocumentViewTabPlacement.Right => TabsPlacement.Right,
        _ => TabsPlacement.Top
    };

    private static TabsVariant ToTabsVariant(DocumentViewTabVariant variant) => variant switch
    {
        DocumentViewTabVariant.Underline => TabsVariant.Underline,
        DocumentViewTabVariant.Primary => TabsVariant.Primary,
        DocumentViewTabVariant.Secondary => TabsVariant.Secondary,
        DocumentViewTabVariant.Text => TabsVariant.Text,
        DocumentViewTabVariant.TextIndicator => TabsVariant.TextIndicator,
        DocumentViewTabVariant.Tonal => TabsVariant.Tonal,
        DocumentViewTabVariant.Filled => TabsVariant.Filled,
        DocumentViewTabVariant.Outlined => TabsVariant.Outlined,
        _ => TabsVariant.Default
    };

    private static TabLabelRotation ToRotation(DocumentViewTabRotation rotation) => rotation switch
    {
        DocumentViewTabRotation.Rotate90 => TabLabelRotation.Rotate90,
        DocumentViewTabRotation.Rotate180 => TabLabelRotation.Rotate180,
        DocumentViewTabRotation.Rotate270 => TabLabelRotation.Rotate270,
        _ => TabLabelRotation.None
    };

    private static SplitPaneOrientation ToSplitPaneOrientation(DocumentViewSplitAxis axis) =>
        axis == DocumentViewSplitAxis.Vertical
            ? SplitPaneOrientation.Vertical
            : SplitPaneOrientation.Horizontal;

    private IReadOnlyList<DocumentViewDescriptor> VisibleViews(LierneDocumentViewGroup group) =>
        group.AdditionalViews.Count == 0 ? group.Views : group.Views.Where(view => IsVisible(group, view.Id)).ToArray();

    private IReadOnlyList<DocumentViewDescriptor> AvailableViews(LierneDocumentViewGroup group) =>
        group.Views.Where(view => !IsVisible(group, view.Id)).ToArray();

    private bool IsVisible(LierneDocumentViewGroup group, DocumentViewId id) =>
        !group.AdditionalViews.Contains(id) ||
        Document.OpenedAdditionalViews?.Contains(id) == true ||
        Document.SelectedView == id ||
        (Document.GroupSelectedViews?.TryGetValue(group.Index, out var saved) == true && saved == id);

    private EventCallback<int> ViewChanged(
        LierneDocumentViewGroup group,
        IReadOnlyList<DocumentViewDescriptor> visibleViews) =>
        EventCallback.Factory.Create<int>(this, index =>
        {
            if ((uint)index < (uint)visibleViews.Count)
            {
                SelectView(group, visibleViews[index].Id);
            }
        });

    private int SelectedIndex(LierneDocumentViewGroup group, IReadOnlyList<DocumentViewDescriptor> visibleViews)
    {
        var selected = SelectedView(group);
        for (var index = 0; index < visibleViews.Count; index++)
        {
            if (visibleViews[index].Id == selected)
            {
                return index;
            }
        }

        return 0;
    }

    private DocumentViewId? SelectedView(LierneDocumentViewGroup group)
    {
        if (Document.SelectedView is { } active && group.Contains(active))
        {
            return active;
        }

        if (Document.GroupSelectedViews is { } selections &&
            selections.TryGetValue(group.Index, out var saved) &&
            group.Contains(saved))
        {
            return saved;
        }

        var descriptor = Catalog.Documents.FirstOrDefault(document => document.Id == Document.TypeId);
        if (descriptor?.DefaultView is { } fallback && group.Contains(fallback))
        {
            return fallback;
        }

        return group.Views.FirstOrDefault()?.Id;
    }

    private void SelectView(LierneDocumentViewGroup group, DocumentViewId view) =>
        Documents.SetGroupSelectedView(Document.Id, group.Index, view);

    private void SplitFractionChanged(int splitIndex, double fraction) =>
        Documents.SetSplitFraction(Document.Id, splitIndex, fraction);

    private double SplitFraction(LierneDocumentViewSplit split) =>
        Document.SplitFractions is { } fractions &&
        fractions.TryGetValue(split.Index, out var saved)
            ? DocumentViewSplitLayout.ClampFraction(saved)
            : split.Fraction;

    private LierneDocumentInstance? _parameterDocument;
    private LierneDocumentViewLayout? _parameterLayout;
    private readonly Dictionary<DocumentViewId, Dictionary<string, object?>> _viewParameters = [];

    private Dictionary<string, object?> ViewParameters(DocumentViewDescriptor view)
    {
        // Blazor compares the DynamicComponent parameter dictionary by reference. Reusing it is
        // only safe while the document snapshot and the layout it was built from are unchanged.
        if (!ReferenceEquals(_parameterDocument, Document) || !ReferenceEquals(_parameterLayout, Layout))
        {
            _parameterDocument = Document;
            _parameterLayout = Layout;
            _viewParameters.Clear();
        }

        if (!_viewParameters.TryGetValue(view.Id, out var parameters))
        {
            parameters = new Dictionary<string, object?>
            {
                [nameof(LierneDocumentViewComponent.Context)] = new LierneDocumentViewContext(
                    Document,
                    view,
                    Commands,
                    Documents,
                    Localizer,
                    Services)
            };
            _viewParameters.Add(view.Id, parameters);
        }

        return parameters;
    }
}
