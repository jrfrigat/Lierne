using Flare.Components;
using Flare.Icons;
using Microsoft.AspNetCore.Components;

namespace Lierne;

/// <summary>Lets a host draw controls for a tool region or its collapsed rail.</summary>
/// <param name="Region">The region that contains the tools or documents.</param>
/// <param name="Title">The title of the selected item in the region.</param>
/// <param name="Pinned">Whether the expanded region stays open.</param>
/// <param name="Collapsed">Whether the region is currently represented by its rail.</param>
/// <param name="TogglePin">Pins the region or returns it to the collapsed rail.</param>
/// <param name="ToggleCollapse">Expands a collapsed region or returns it to its rail.</param>
public sealed record LierneSidePanelContext(
    LierneToolRegion Region,
    string Title,
    bool Pinned,
    bool Collapsed,
    EventCallback TogglePin,
    EventCallback ToggleCollapse)
{
    /// <summary>Gets the tabs shown in the region, in split and group order.</summary>
    public IReadOnlyList<LierneSidePanelItem> Items { get; init; } = [];

    /// <summary>Gets the edge that carries the region's collapsed rail.</summary>
    public TabsPlacement Placement { get; init; } = TabsPlacement.Top;

    /// <summary>Gets the visual variant configured for the collapsed rail.</summary>
    public TabsVariant Variant { get; init; } = TabsVariant.Default;

    /// <summary>Gets the label rotation configured for the region's tabs.</summary>
    public TabLabelRotation Rotation { get; init; } = TabLabelRotation.None;

    /// <summary>Gets whether the active item in the region can be closed.</summary>
    public bool CanClose { get; init; }

    /// <summary>Closes the active item in the region.</summary>
    public EventCallback Close { get; init; }
}

/// <summary>Describes a visible item offered by a collapsed region rail.</summary>
/// <param name="Key">The stable key of the dock item.</param>
/// <param name="Title">The localized tab title.</param>
/// <param name="Icon">The tab icon when provided by the item.</param>
/// <param name="Active">Whether this tab is selected within its group.</param>
/// <param name="Open">Selects the item and reveals its region, if it is not already visible.</param>
public sealed record LierneSidePanelItem(
    string Key,
    string Title,
    FlareIcon? Icon,
    bool Active,
    EventCallback Open);
