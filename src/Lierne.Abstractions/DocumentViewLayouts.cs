namespace Lierne;

/// <summary>Chooses the axis of a document view split.</summary>
public enum DocumentViewSplitAxis
{
    /// <summary>The first layout is left of the second; the splitter resizes widths.</summary>
    Horizontal,

    /// <summary>The first layout is above the second; the splitter resizes heights.</summary>
    Vertical
}

/// <summary>Chooses where a tab group shows its tab strip.</summary>
public enum DocumentViewTabPlacement
{
    /// <summary>The tab strip is above the views. The default.</summary>
    Top,

    /// <summary>The tab strip is below the views, for example for a results group.</summary>
    Bottom,

    /// <summary>The tab strip is to the left of the views; the labels run vertically.</summary>
    Left,

    /// <summary>The tab strip is to the right of the views; the labels run vertically.</summary>
    Right
}

/// <summary>Chooses the visual treatment of a document view tab strip.</summary>
public enum DocumentViewTabVariant
{
    /// <summary>The active theme's default tab style.</summary>
    Default,

    /// <summary>A full-width underline indicator.</summary>
    Underline,

    /// <summary>A content-hugging underline indicator with rounded top corners.</summary>
    Primary,

    /// <summary>A quieter underline variant for a second level of tabs.</summary>
    Secondary,

    /// <summary>No persistent indicator; the active tab is colour and weight only.</summary>
    Text,

    /// <summary>A thin outer-edge indicator: neutral at rest, hover preview and primary active line.</summary>
    TextIndicator,

    /// <summary>A soft tonal pill behind the active tab.</summary>
    Tonal,

    /// <summary>A solid accent pill behind the active tab.</summary>
    Filled,

    /// <summary>Bordered card tabs that connect to the panel below.</summary>
    Outlined
}

/// <summary>Chooses the rotation applied to document view tab labels.</summary>
public enum DocumentViewTabRotation
{
    /// <summary>No rotation. The default.</summary>
    None,

    /// <summary>Rotate the label 90 degrees clockwise.</summary>
    Rotate90,

    /// <summary>Rotate the label 180 degrees.</summary>
    Rotate180,

    /// <summary>Rotate the label 270 degrees clockwise.</summary>
    Rotate270
}

/// <summary>
/// Describes how a document type arranges the views contributed to it. A descriptor without a layout
/// shows every view in one tab strip; a layout can place tab groups above, below or beside each other.
/// </summary>
public abstract record DocumentViewLayout;

/// <summary>
/// A tab group. The explicit list defines the tabs and their order; a null or empty list collects every
/// view of the document type that no other part of the layout references, in catalog order.
/// </summary>
/// <param name="Views">The views of the group, or <see langword="null"/> to collect the unreferenced views.</param>
public sealed record DocumentViewTabsLayout(IReadOnlyList<DocumentViewId>? Views = null)
    : DocumentViewLayout
{
    /// <summary>Gets where the group shows its tab strip. The default is <see cref="DocumentViewTabPlacement.Top"/>.</summary>
    public DocumentViewTabPlacement Placement { get; init; } = DocumentViewTabPlacement.Top;

    /// <summary>Gets the visual treatment of the tab strip. The default is the active theme's style.</summary>
    public DocumentViewTabVariant Variant { get; init; } = DocumentViewTabVariant.Default;

    /// <summary>Gets the rotation applied to the tab labels. The default is no rotation.</summary>
    public DocumentViewTabRotation Rotation { get; init; } = DocumentViewTabRotation.None;

    /// <summary>
    /// Gets whether the group paints its tab strip. Set to <see langword="false"/> for a group whose
    /// single view should fill the branch without chrome; a group with several views then shows the
    /// selected view only. The default is <see langword="true"/>.
    /// </summary>
    public bool ShowTabs { get; init; } = true;

    /// <summary>
    /// Offers views assigned by the layout resolver in an add-view menu. Explicitly listed views
    /// remain visible from the start. This option applies only when <see cref="ShowTabs"/> is true.
    /// </summary>
    public bool ShowAdditionalViewsMenu { get; init; }
}

/// <summary>
/// A split between two layouts. The first branch takes <see cref="FirstFraction"/> of the split axis;
/// the effective value is clamped to <see cref="MinimumFraction"/>..<see cref="MaximumFraction"/>.
/// </summary>
/// <param name="First">The layout of the first (left or top) branch.</param>
/// <param name="Second">The layout of the second (right or bottom) branch.</param>
/// <param name="Axis">The split axis.</param>
/// <param name="FirstFraction">The initial share of the first branch, from 0.05 to 0.95.</param>
public sealed record DocumentViewSplitLayout(
    DocumentViewLayout First,
    DocumentViewLayout Second,
    DocumentViewSplitAxis Axis = DocumentViewSplitAxis.Horizontal,
    double FirstFraction = 0.5)
    : DocumentViewLayout
{
    /// <summary>The smallest share the first branch may take.</summary>
    public const double MinimumFraction = 0.05;

    /// <summary>The largest share the first branch may take.</summary>
    public const double MaximumFraction = 0.95;

    /// <summary>Clamps a first-branch share to the accepted range.</summary>
    /// <param name="fraction">The share to clamp.</param>
    /// <returns>The share within 0.05..0.95, or 0.5 when it is not a finite number.</returns>
    public static double ClampFraction(double fraction) =>
        double.IsFinite(fraction)
            ? Math.Clamp(fraction, MinimumFraction, MaximumFraction)
            : 0.5;
}
