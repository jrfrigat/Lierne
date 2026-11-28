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
        [nameof(FlareDockWorkspace.GroupActionsTemplate)] = EnableSidePanels ? RenderSideActions : null,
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

    private DockGroup? SideControlGroup(LierneToolRegion region)
    {
        var split = FindSplit(_layout, region == LierneToolRegion.Left ? "split:left" : "split:right");
        return FirstGroup(region == LierneToolRegion.Left ? split?.First : split?.Second);
    }

    private static DockGroup? FirstGroup(DockNode? node) => node switch
    {
        DockGroup { Items.Length: > 0 } group => group,
        DockSplit split => FirstGroup(split.First) ?? FirstGroup(split.Second),
        _ => null
    };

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
        if (SideControlGroup(region) is { } group)
        {
            var context = CreateSideContext(region, group);
            builder.AddContent(0, (SidePanelRail ?? DefaultSideRail)(context));
        }
    };
#else
    private static IReadOnlyDictionary<string, object?> SideDockAttributes { get; } = new Dictionary<string, object?>();
#endif
}
