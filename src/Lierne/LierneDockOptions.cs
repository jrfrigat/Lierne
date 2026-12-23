using Flare.Components;

namespace Lierne;

/// <summary>How the workspace arranges the bottom dock relative to the side docks.</summary>
public enum LierneDockLayout
{
    /// <summary>The bottom dock spans the full shell width below the side docks.</summary>
    BottomFullWidth,

    /// <summary>The bottom dock sits between the side docks.</summary>
    BottomBetweenSides
}

/// <summary>Tab presentation of one tool region.</summary>
/// <param name="Placement">The edge of the region that carries the pinned tab strip.</param>
/// <param name="PinnedVariant">The visual variant of the pinned tab strip.</param>
/// <param name="CollapsedVariant">The visual variant of the collapsed rail.</param>
/// <param name="Rotation">The rotation applied to tab labels in both states.</param>
public sealed record LiernePanelTabsOptions(
    TabsPlacement Placement = TabsPlacement.Bottom,
    TabsVariant PinnedVariant = TabsVariant.Default,
    TabsVariant CollapsedVariant = TabsVariant.Default,
    TabLabelRotation Rotation = TabLabelRotation.None)
{
    /// <summary>Gets the glyph size of icons in the expanded group's tab strip, as any CSS length.
    /// Left null, the strip takes the theme's shared tab icon role.</summary>
    public string? IconSize { get; init; }

    /// <summary>The presentation used for a panel the host did not configure.</summary>
    public static LiernePanelTabsOptions Default { get; } = new();
}

/// <summary>Tab presentation of the main document groups.</summary>
/// <param name="Placement">The edge of each main document group that carries its tab strip.</param>
/// <param name="Variant">The visual variant of the main document tab strips.</param>
/// <param name="Rotation">The rotation applied to labels in the main document tab strips.</param>
public sealed record LierneDocumentTabsOptions(
    TabsPlacement Placement = TabsPlacement.Top,
    TabsVariant Variant = TabsVariant.Default,
    TabLabelRotation Rotation = TabLabelRotation.None)
{
    /// <summary>Gets the glyph size of icons in the main document tab strips, as any CSS length.
    /// Left null, the strips take the theme's shared tab icon role.</summary>
    public string? IconSize { get; init; }

    /// <summary>The presentation used when the host did not configure main document tabs.</summary>
    public static LierneDocumentTabsOptions Default { get; } = new();
}

/// <summary>Dock layout and tab presentation of the workspace.</summary>
/// <param name="Layout">How the bottom dock is arranged relative to the side docks.</param>
/// <param name="Left">The tab presentation of the left panel; null uses the defaults.</param>
/// <param name="Right">The tab presentation of the right panel; null uses the defaults.</param>
/// <param name="Bottom">The tab presentation of the bottom panel; null uses the defaults.</param>
public sealed record LierneDockOptions(
    LierneDockLayout Layout = LierneDockLayout.BottomFullWidth,
    LiernePanelTabsOptions? Left = null,
    LiernePanelTabsOptions? Right = null,
    LiernePanelTabsOptions? Bottom = null)
{
    /// <summary>The options used when the host does not configure the workspace.</summary>
    public static LierneDockOptions Default { get; } = new();

    /// <summary>Gets the tab presentation of the main document groups; null uses
    /// <see cref="LierneDocumentTabsOptions.Default"/>.</summary>
    public LierneDocumentTabsOptions? Documents { get; init; }

    /// <summary>Returns the tab presentation used for the main document groups.</summary>
    /// <returns>The configured options or <see cref="LierneDocumentTabsOptions.Default"/>.</returns>
    public LierneDocumentTabsOptions ForDocuments() => Documents ?? LierneDocumentTabsOptions.Default;

    /// <summary>Returns the tab presentation of a region, falling back to the defaults.</summary>
    /// <param name="region">The tool region.</param>
    /// <returns>The configured options or <see cref="LiernePanelTabsOptions.Default"/>.</returns>
    public LiernePanelTabsOptions ForRegion(LierneToolRegion region) => region switch
    {
        LierneToolRegion.Left => Left ?? LiernePanelTabsOptions.Default,
        LierneToolRegion.Right => Right ?? LiernePanelTabsOptions.Default,
        _ => Bottom ?? LiernePanelTabsOptions.Default
    };
}
