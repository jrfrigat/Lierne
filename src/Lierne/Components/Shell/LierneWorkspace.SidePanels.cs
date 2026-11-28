using Flare.Components.IDE;
using Microsoft.AspNetCore.Components;

namespace Lierne;

public partial class LierneWorkspace
{
    [Inject] private LierneSidePanelService SidePanels { get; set; } = default!;

    /// <summary>Enables pin, collapse and overlay controls for the side regions.</summary>
    [Parameter]
    public bool EnableSidePanels { get; set; }

    /// <summary>Chooses the edge that carries the tabs of each side group.</summary>
    [Parameter]
    public TabStripPlacement SideTabStripPlacement { get; set; }

    /// <summary>Renders a caption above the content of each enabled side group.</summary>
    /// <remarks>The default strip actions are omitted when a caption is supplied.</remarks>
    [Parameter]
    public RenderFragment<LierneSidePanelContext>? SidePanelCaption { get; set; }

    /// <summary>Gets or sets whether enabled side groups show tabs while unpinned.</summary>
    [Parameter]
    public bool ShowUnpinnedSideTabs { get; set; } = true;

    /// <summary>Replaces the default controls inside each expanded side region.</summary>
    [Parameter]
    public RenderFragment<LierneSidePanelContext>? SidePanelActions { get; set; }

    /// <summary>Replaces the default reveal control in each side rail.</summary>
    [Parameter]
    public RenderFragment<LierneSidePanelContext>? SidePanelRail { get; set; }

    /// <summary>Supplies initial side states when no workspace layout has been saved.</summary>
    [Parameter]
    public Func<LierneToolRegion, LiernePanelState?>? InitialSidePanelState { get; set; }

    private static bool IsSideRegion(LierneToolRegion region) =>
        region is LierneToolRegion.Left or LierneToolRegion.Right;

    private void InitializeSidePanels()
    {
        if (EnableSidePanels && InitialSidePanelState is { } initial)
        {
            ApplyInitialSidePanel(LierneToolRegion.Left, initial(LierneToolRegion.Left));
            ApplyInitialSidePanel(LierneToolRegion.Right, initial(LierneToolRegion.Right));
            SidePanels.NotifyChanged();
        }

        SidePanels.Changed += OnSidePanelsChanged;
        if (ToolWindows is LierneToolWindowService service)
        {
            service.Shown += OnVisibleToolShown;
        }
    }

    private void ApplyInitialSidePanel(LierneToolRegion region, LiernePanelState? initial)
    {
        if (initial is not null)
        {
            SidePanels.Store(region, CoercePanel(initial, SidePanels.Get(region)));
        }
    }

    private void DisposeSidePanels()
    {
        SidePanels.Changed -= OnSidePanelsChanged;
        if (ToolWindows is LierneToolWindowService service)
        {
            service.Shown -= OnVisibleToolShown;
        }
    }

    private void OnSidePanelsChanged() => _ = InvokeAsync(() =>
    {
        if (!_disposed && _workspaceReady && EnableSidePanels)
        {
            SaveWorkspace();
            StateHasChanged();
        }
    });

    private void RevealSidePanel(LierneToolRegion region)
    {
        if (EnableSidePanels && IsSideRegion(region) && SidePanels.Get(region) is { Collapsed: true } state)
        {
            SidePanels.Set(region, state.Pinned, collapsed: false);
        }
    }

    private void OnVisibleToolShown(ToolWindowId tool)
    {
        if (!_workspaceReady || _applying || !EnableSidePanels)
        {
            return;
        }

        _ = InvokeAsync(() =>
        {
            if (_disposed || Panels.Get(tool) is not { } placement || !IsSideRegion(placement.Region) ||
                SidePanels.Get(placement.Region) is not { Collapsed: true } state)
            {
                return;
            }

            SidePanels.Store(placement.Region, state with { ToolKey = tool.Value });
            var key = LierneDockLayoutAdapter.PanelKey(tool);
            _layout = LierneDockLayoutAdapter.SelectItem(_layout, key) ?? _layout;
            _canonicalLayout = LierneDockLayoutAdapter.SelectItem(_canonicalLayout, key) ?? _canonicalLayout;
            RevealSidePanel(placement.Region);
        });
    }

    private static LiernePanelState PersistentSidePanel(LiernePanelState state) =>
        state.Pinned ? state : state with { Collapsed = true };

#if LIERNE_FLARE_SIDE_DOCK
    private IReadOnlyDictionary<string, object?> SideDockAttributes => new Dictionary<string, object?>
    {
        [nameof(FlareDockWorkspace.TabStripPlacementForGroup)] =
            (Func<DockGroup, TabStripPlacement>)(group => CompressDockTabs(group) ? SideTabStripPlacement : TabStripPlacement.Top),
        [nameof(FlareDockWorkspace.StartPanel)] = GetSidePanel(LierneToolRegion.Left, "split:left"),
        [nameof(FlareDockWorkspace.EndPanel)] = GetSidePanel(LierneToolRegion.Right, "split:right"),
        [nameof(FlareDockWorkspace.GroupCaptionTemplate)] = EnableSidePanels && SidePanelCaption is not null
            ? (Func<DockGroup, RenderFragment?>)RenderSideCaption
            : null,
        [nameof(FlareDockWorkspace.ShowTabStripForGroup)] = EnableSidePanels && !ShowUnpinnedSideTabs
            ? (Func<DockGroup, bool>)ShowGroupTabs
            : null,
        [nameof(FlareDockWorkspace.GroupActionsTemplate)] =
            EnableSidePanels && (SidePanelCaption is null || SidePanelActions is not null) ? RenderSideActions : null,
        [nameof(FlareDockWorkspace.SideRailTemplate)] = EnableSidePanels ? RenderSideRail : null,
        [nameof(FlareDockWorkspace.OverlayDismissed)] = EventCallback.Factory.Create<DockPanelSide>(this, DismissSideOverlay)
    };

    private DockSidePanel? GetSidePanel(LierneToolRegion region, string key)
    {
        if (!EnableSidePanels || FindSplit(_layout, key) is null)
        {
            return null;
        }

        var state = SidePanels.Get(region);
        var mode = state.Collapsed ? DockSidePanelMode.Collapsed :
            state.Pinned ? DockSidePanelMode.Docked : DockSidePanelMode.Overlay;
        return new DockSidePanel(key, mode);
    }

    private static LierneToolRegion ToolRegion(DockPanelSide side) =>
        side == DockPanelSide.Start ? LierneToolRegion.Left : LierneToolRegion.Right;

    private void DismissSideOverlay(DockPanelSide side)
    {
        var region = ToolRegion(side);
        if (SidePanels.Get(region) is { Pinned: false, Collapsed: false })
        {
            SidePanels.Set(region, pinned: false, collapsed: true);
        }
    }

    private LierneSidePanelContext CreateSideContext(LierneToolRegion region, DockGroup group)
    {
        var state = SidePanels.Get(region);
        return new LierneSidePanelContext(
            region, GroupLabel(group), state.Pinned, state.Collapsed,
            EventCallback.Factory.Create(this, () => ToggleSidePin(region)),
            EventCallback.Factory.Create(this, () => ToggleSideCollapse(region)));
    }

    private void ToggleSidePin(LierneToolRegion region)
    {
        var state = SidePanels.Get(region);
        SidePanels.Set(region, pinned: !state.Pinned, collapsed: state.Pinned);
    }

    private void ToggleSideCollapse(LierneToolRegion region)
    {
        var state = SidePanels.Get(region);
        SidePanels.Set(region, state.Pinned, !state.Collapsed);
    }

    private DockGroup? SideControlGroup(LierneToolRegion region) => FirstGroup(SideBranch(region));

    private DockNode? SideBranch(LierneToolRegion region)
    {
        var split = FindSplit(_layout, region == LierneToolRegion.Left ? "split:left" : "split:right");
        return region == LierneToolRegion.Left ? split?.First : split?.Second;
    }

    private static DockGroup? FirstGroup(DockNode? node) => node switch
    {
        DockGroup { Items.Length: > 0 } group => group,
        DockSplit split => FirstGroup(split.First) ?? FirstGroup(split.Second),
        _ => null
    };

    private RenderFragment? RenderSideCaption(DockGroup group) =>
        SidePanelCaption is { } caption &&
        LierneDockLayoutAdapter.ToolRegionOf(_layout, group.Key) is { } region && IsSideRegion(region)
            ? caption(CreateSideContext(region, group))
            : null;

    private bool ShowGroupTabs(DockGroup group) =>
        LierneDockLayoutAdapter.ToolRegionOf(_layout, group.Key) is not { } region ||
        !IsSideRegion(region) ||
        SidePanels.Get(region).Pinned;

    private RenderFragment<DockGroup> RenderSideActions => group => builder =>
    {
        if (LierneDockLayoutAdapter.ToolRegionOf(_layout, group.Key) is { } region &&
            IsSideRegion(region) && SideControlGroup(region)?.Key == group.Key)
        {
            var context = CreateSideContext(region, group);
            builder.AddContent(0, (SidePanelActions ?? DefaultSideActions)(context));
        }
    };

    private RenderFragment<DockPanelSide> RenderSideRail => side => builder =>
    {
        var region = ToolRegion(side);
        if (SideBranch(region) is { } branch && FirstGroup(branch) is { } group)
        {
            var items = new List<LierneSidePanelItem>();
            CollectSideRailItems(branch, region, items);
            var context = CreateSideContext(region, group) with { Items = items.AsReadOnly() };
            builder.AddContent(0, (SidePanelRail ?? DefaultSideRail)(context));
        }
    };

    private void CollectSideRailItems(DockNode node, LierneToolRegion region, List<LierneSidePanelItem> items)
    {
        if (node is DockSplit split)
        {
            CollectSideRailItems(split.First, region, items);
            CollectSideRailItems(split.Second, region, items);
        }
        else if (node is DockGroup group)
        {
            foreach (var key in group.Items)
            {
                if (Entry(key) is not { } entry)
                {
                    continue;
                }

                var item = _items[entry.ItemIndex];
                items.Add(new LierneSidePanelItem(
                    key, item.Title, item.Icon, group.ActiveKey == key,
                    EventCallback.Factory.Create(this, () => OpenSideRailItemAsync(region, key))));
            }
        }
    }

    private async Task OpenSideRailItemAsync(LierneToolRegion region, string key)
    {
        if (_disposed || !_workspaceReady || !EnableSidePanels ||
            FindItemGroup(SideBranch(region), key) is not { } group ||
            !CanRequest(DockAction.Activate, key, group.Key))
        {
            return;
        }

        var previous = _layout;
        if (LierneDockLayoutAdapter.SelectItem(previous, key) is { } proposed)
        {
            await ApplyChangeAsync(new DockLayoutChange(DockAction.Activate, key, group.Key, previous, proposed));
            if (FindItemGroup(SideBranch(region), key)?.ActiveKey == key)
            {
                RevealSidePanel(region);
            }
        }
    }

    private static DockGroup? FindItemGroup(DockNode? node, string key) => node switch
    {
        DockGroup group when group.Items.AsSpan().Contains(key) => group,
        DockSplit split => FindItemGroup(split.First, key) ?? FindItemGroup(split.Second, key),
        _ => null
    };
#else
    private static IReadOnlyDictionary<string, object?> SideDockAttributes { get; } = new Dictionary<string, object?>();
#endif
}
