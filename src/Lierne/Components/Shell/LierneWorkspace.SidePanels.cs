using Flare.Components;
using Flare.Components.IDE;
using Microsoft.AspNetCore.Components;

namespace Lierne;

public partial class LierneWorkspace
{
    [Inject] private LierneSidePanelService SidePanels { get; set; } = default!;

    /// <summary>Enables pin, collapse and overlay controls for the side regions.</summary>
    [Parameter]
    public bool EnableSidePanels { get; set; }

    /// <summary>Configures the dock layout and tab presentation of the main document groups and tool panels.</summary>
    [Parameter]
    public LierneDockOptions? DockOptions { get; set; }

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

    /// <summary>Enables pin, collapse and the collapsed rail for the bottom dock.</summary>
    [Parameter]
    public bool EnableBottomPanel { get; set; }

    /// <summary>Replaces the default header shown above the bottom dock.</summary>
    [Parameter]
    public RenderFragment<LierneSidePanelContext>? BottomPanelCaption { get; set; }

    /// <summary>Replaces the default tab strip shown while the bottom dock is collapsed.</summary>
    [Parameter]
    public RenderFragment<LierneSidePanelContext>? BottomPanelRail { get; set; }

    private static bool IsSideRegion(LierneToolRegion region) =>
        region is LierneToolRegion.Left or LierneToolRegion.Right;

    private bool IsCollapsibleRegion(LierneToolRegion region) =>
        (EnableSidePanels && IsSideRegion(region)) ||
        (EnableBottomPanel && region == LierneToolRegion.Bottom);

    private void InitializeSidePanels()
    {
        if (InitialSidePanelState is { } initial)
        {
            if (EnableSidePanels)
            {
                ApplyInitialSidePanel(LierneToolRegion.Left, initial(LierneToolRegion.Left));
                ApplyInitialSidePanel(LierneToolRegion.Right, initial(LierneToolRegion.Right));
            }

            if (EnableBottomPanel)
            {
                ApplyInitialSidePanel(LierneToolRegion.Bottom, initial(LierneToolRegion.Bottom));
            }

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
        if (_disposed || !_workspaceReady || !(EnableSidePanels || EnableBottomPanel))
        {
            return;
        }

        // Pin, collapse and overlay changes are captured by the cached DockSidePanel values.
        _sideDockAttributes = null;
        SaveWorkspace();
        StateHasChanged();
    });

    private void RevealSidePanel(LierneToolRegion region)
    {
        if (!IsCollapsibleRegion(region) || SidePanels.Get(region) is not { Collapsed: true } state)
        {
            return;
        }

        SidePanels.Set(region, state.Pinned, collapsed: false);
    }

    private void OnVisibleToolShown(ToolWindowId tool)
    {
        if (!_workspaceReady || _applying || !(EnableSidePanels || EnableBottomPanel))
        {
            return;
        }

        _ = InvokeAsync(async () =>
        {
            if (_disposed || Panels.Get(tool) is not { } placement || !IsCollapsibleRegion(placement.Region))
            {
                return;
            }

            var key = LierneDockLayoutAdapter.PanelKey(tool);
            if (placement.Region == LierneToolRegion.Bottom)
            {
                await OpenBottomItemAsync(key);
            }
            else
            {
                await OpenSideRailItemAsync(placement.Region, key);
            }

            if (!_disposed)
            {
                StateHasChanged();
            }
        });
    }

    private static LiernePanelState PersistentSidePanel(LiernePanelState state) =>
        state.Pinned ? state : state with { Collapsed = true };

    private DockSidePanel? _leftSidePanel;
    private DockSidePanel? _rightSidePanel;
    private DockSidePanel? _bottomSidePanel;
    private Func<DockGroup, DockGroupTabs>? _groupTabsDelegate;
    private Func<DockGroup, RenderFragment?>? _groupCaptionDelegate;
    private Func<DockGroup, bool>? _showTabStripDelegate;
    private RenderFragment<DockGroup>? _sideActionsDelegate;
    private RenderFragment<DockPanelSide>? _sideRailDelegate;
    private EventCallback<DockPanelSide>? _overlayDismissed;

    internal IReadOnlyDictionary<string, object?> SideDockAttributes =>
        _sideDockAttributes ??= BuildSideDockAttributes();

    // FlareDockWorkspace 0.70.0 compares the layout-related inputs by reference (the dock panels)
    // or equality (the delegates) to decide whether to rebuild its geometry. Keep both stable while
    // they did not change, so a model-only re-render does not invalidate the accepted dock.
    private Func<DockGroup, DockGroupTabs> GroupTabsDelegate => _groupTabsDelegate ??= GroupTabsFor;

    private Func<DockGroup, RenderFragment?> GroupCaptionTemplate => _groupCaptionDelegate ??= group =>
    {
        if (EnableBottomPanel && IsBottomControlGroup(group))
        {
            return (BottomPanelCaption ?? DefaultBottomCaption)(
                CreateSideContext(LierneToolRegion.Bottom, group));
        }

        return EnableSidePanels && SidePanelCaption is not null ? RenderSideCaption(group) : null;
    };

    private Func<DockGroup, bool> ShowTabStripDelegate => _showTabStripDelegate ??= ShowGroupTabs;

    private RenderFragment<DockGroup> SideActionsTemplate => _sideActionsDelegate ??= RenderSideActions;

    private RenderFragment<DockPanelSide> SideRailTemplate => _sideRailDelegate ??= RenderSideRail;

    private EventCallback<DockPanelSide> OverlayDismissed =>
        _overlayDismissed ??= EventCallback.Factory.Create<DockPanelSide>(this, DismissSideOverlay);

    private Dictionary<string, object?> BuildSideDockAttributes() => new()
    {
        [nameof(FlareDockWorkspace.GroupTabs)] = GroupTabsDelegate,
        [nameof(FlareDockWorkspace.StartPanel)] = GetSidePanel(LierneToolRegion.Left, "split:left"),
        [nameof(FlareDockWorkspace.EndPanel)] = GetSidePanel(LierneToolRegion.Right, "split:right"),
        [nameof(FlareDockWorkspace.BottomPanel)] = GetBottomPanel("split:bottom"),
        [nameof(FlareDockWorkspace.GroupCaptionTemplate)] = GroupCaptionTemplate,
        [nameof(FlareDockWorkspace.ShowTabStripForGroup)] =
            (EnableSidePanels || EnableBottomPanel) && !ShowUnpinnedSideTabs
                ? ShowTabStripDelegate
                : null,
        [nameof(FlareDockWorkspace.GroupActionsTemplate)] =
            EnableSidePanels && (SidePanelCaption is null || SidePanelActions is not null)
                ? SideActionsTemplate
                : null,
        [nameof(FlareDockWorkspace.SideRailTemplate)] =
            EnableSidePanels || EnableBottomPanel ? SideRailTemplate : null,
        [nameof(FlareDockWorkspace.OverlayDismissed)] = OverlayDismissed
    };

    private DockGroupTabs GroupTabsFor(DockGroup group)
    {
        var dockOptions = DockOptions ?? LierneDockOptions.Default;
        if (LierneDockLayoutAdapter.DocumentRegionOf(_layout, group.Key) == LierneDockLocation.Main)
        {
            var options = dockOptions.ForDocuments();
            return new DockGroupTabs(options.Placement, options.Variant, options.Rotation)
            {
                IconSize = options.IconSize
            };
        }

        if (LierneDockLayoutAdapter.ToolRegionOf(_layout, group.Key) is not { } region)
        {
            return new DockGroupTabs();
        }

        var panelOptions = dockOptions.ForRegion(region);
        return new DockGroupTabs(panelOptions.Placement, panelOptions.PinnedVariant, panelOptions.Rotation)
        {
            IconSize = panelOptions.IconSize
        };
    }

    private LiernePanelTabsOptions DockOptionsFor(LierneToolRegion region) =>
        (DockOptions ?? LierneDockOptions.Default).ForRegion(region);

    private DockSidePanel? GetSidePanel(LierneToolRegion region, string key)
    {
        if (!EnableSidePanels || FindSplit(_layout, key) is null)
        {
            return null;
        }

        var state = SidePanels.Get(region);
        var mode = state.Collapsed ? DockSidePanelMode.Collapsed :
            state.Pinned ? DockSidePanelMode.Docked : DockSidePanelMode.Overlay;
        var cached = region == LierneToolRegion.Left ? _leftSidePanel : _rightSidePanel;
        if (cached is not null && cached.SplitKey == key && cached.Mode == mode)
        {
            return cached;
        }

        var panel = new DockSidePanel(key, mode);
        if (region == LierneToolRegion.Left)
        {
            _leftSidePanel = panel;
        }
        else
        {
            _rightSidePanel = panel;
        }

        return panel;
    }

    private DockSidePanel? GetBottomPanel(string key)
    {
        if (!EnableBottomPanel || FindSplit(_layout, key) is null)
        {
            return null;
        }

        var state = SidePanels.Get(LierneToolRegion.Bottom);
        var mode = state.Collapsed ? DockSidePanelMode.Collapsed :
            state.Pinned ? DockSidePanelMode.Docked : DockSidePanelMode.Overlay;
        if (_bottomSidePanel is not null && _bottomSidePanel.SplitKey == key &&
            _bottomSidePanel.Mode == mode)
        {
            return _bottomSidePanel;
        }

        _bottomSidePanel = new DockSidePanel(key, mode);
        return _bottomSidePanel;
    }

    private static LierneToolRegion ToolRegion(DockPanelSide side) => side switch
    {
        DockPanelSide.Start => LierneToolRegion.Left,
        DockPanelSide.End => LierneToolRegion.Right,
        _ => LierneToolRegion.Bottom
    };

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
        var tabs = DockOptionsFor(region);
        var active = group.ActiveKey is { } activeKey && Entry(activeKey) is { } activeEntry
            ? _items[activeEntry.ItemIndex]
            : null;
        return new LierneSidePanelContext(
            region, GroupLabel(group), state.Pinned, state.Collapsed,
            EventCallback.Factory.Create(this, () => ToggleSidePin(region)),
            EventCallback.Factory.Create(this, () => ToggleSideCollapse(region)))
        {
            Placement = region switch
            {
                LierneToolRegion.Left => TabsPlacement.Left,
                LierneToolRegion.Right => TabsPlacement.Right,
                _ => TabsPlacement.Bottom
            },
            Variant = tabs.CollapsedVariant,
            Rotation = tabs.Rotation,
            CanClose = active?.CanClose == true,
            Close = EventCallback.Factory.Create(this, () => CloseGroupActiveAsync(group))
        };
    }

    private async Task CloseGroupActiveAsync(DockGroup group)
    {
        if (_disposed || group.ActiveKey is not { } key || Entry(key) is not { } entry)
        {
            return;
        }

        await CloseItemAsync(_items[entry.ItemIndex]);
    }

    private void ToggleSidePin(LierneToolRegion region)
    {
        if (!IsCollapsibleRegion(region))
        {
            return;
        }

        var state = SidePanels.Get(region);
        SidePanels.Set(region, pinned: !state.Pinned, collapsed: state.Pinned);
    }

    private void ToggleSideCollapse(LierneToolRegion region)
    {
        if (!IsCollapsibleRegion(region))
        {
            return;
        }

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

    // A collapsed region keeps its tabs on the rail instead of repeating them inside the panel, so
    // an unpinned dock (overlay) shows a single tab strip, exactly like the side panels.
    private bool ShowGroupTabs(DockGroup group) =>
        LierneDockLayoutAdapter.ToolRegionOf(_layout, group.Key) is not { } region ||
        !IsCollapsibleRegion(region) ||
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
        if (side == DockPanelSide.Bottom)
        {
            builder.AddContent(0, (BottomPanelRail ?? DefaultBottomRail)(CreateBottomRailContext()));
            return;
        }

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

    private bool IsBottomControlGroup(DockGroup group) =>
        LierneDockLayoutAdapter.ToolRegionOf(_layout, group.Key) == LierneToolRegion.Bottom &&
        BottomControlGroup()?.Key == group.Key;

    private DockGroup? BottomControlGroup() => FirstGroup(FindSplit(_layout, "split:bottom")?.Second);

    private LierneSidePanelContext CreateBottomRailContext()
    {
        var items = BottomRailItems();
        var active = items.FirstOrDefault(item => item.Active);
        var state = SidePanels.Get(LierneToolRegion.Bottom);
        var tabs = DockOptionsFor(LierneToolRegion.Bottom);
        return new LierneSidePanelContext(
            LierneToolRegion.Bottom,
            active?.Title ?? HostLabel("bottomPanel"),
            state.Pinned,
            state.Collapsed,
            EventCallback.Factory.Create(this, () => ToggleSidePin(LierneToolRegion.Bottom)),
            EventCallback.Factory.Create(this, () => ToggleSideCollapse(LierneToolRegion.Bottom)))
        {
            Items = items,
            Placement = TabsPlacement.Bottom,
            Variant = tabs.CollapsedVariant,
            Rotation = tabs.Rotation
        };
    }

    private IReadOnlyList<LierneSidePanelItem> BottomRailItems()
    {
        if (!EnableBottomPanel)
        {
            return [];
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var placement in Panels.Placements)
        {
            if (placement.Region == LierneToolRegion.Bottom)
            {
                keys.Add(LierneDockLayoutAdapter.PanelKey(placement.Panel));
            }
        }

        if (_hasBottomSurface)
        {
            keys.Add(LierneDockLayoutAdapter.BottomKey);
        }

        var candidates = new List<(DockItem Item, string ToolKey)>();
        foreach (var item in _items)
        {
            if (!keys.Contains(item.Key))
            {
                continue;
            }

            var toolKey = item.Key == LierneDockLayoutAdapter.BottomKey
                ? LierneDockLayoutAdapter.BottomKey
                : _entries.TryGetValue(item.Key, out var entry) && entry.Panel is { } panel
                    ? panel.Panel.Value
                    : null;
            if (toolKey is not null)
            {
                candidates.Add((item, toolKey));
            }
        }

        var activeTool = SidePanels.Get(LierneToolRegion.Bottom).ToolKey;
        var activeIndex = candidates.FindIndex(candidate => candidate.ToolKey == activeTool);
        if (activeIndex < 0)
        {
            activeIndex = 0;
        }

        var items = new List<LierneSidePanelItem>(candidates.Count);
        for (var index = 0; index < candidates.Count; index++)
        {
            var (item, _) = candidates[index];
            items.Add(new LierneSidePanelItem(
                item.Key, item.Title, item.Icon, index == activeIndex,
                EventCallback.Factory.Create(this, () => OpenBottomItemAsync(item.Key))));
        }

        return items.AsReadOnly();
    }

    private async Task PreviewBottomRailTabAsync(IReadOnlyList<LierneSidePanelItem> items, TabInteractionEventArgs args)
    {
        // Flare invokes the preview for both keyboard navigation and clicks on a different tab.
        args.Cancel = args.InteractionType != TabInteractionType.Activate ||
                      (uint)args.PanelIndex >= (uint)items.Count ||
                      !await OpenBottomItemAsync(items[args.PanelIndex].Key);
    }

    private async Task<bool> OpenBottomItemAsync(string key)
    {
        // The rail is the only tab strip while the dock is unpinned, so opening an item has to
        // select it in the layout itself; storing the tool key alone would leave the active pane
        // unchanged and the content would not follow the clicked tab.
        if (_disposed || !_workspaceReady || !EnableBottomPanel ||
            FindSplit(_layout, "split:bottom")?.Second is not { } branch ||
            FindItemGroup(branch, key) is not { } group ||
            !CanRequest(DockAction.Activate, key, group.Key))
        {
            return false;
        }

        var previous = _layout;
        if (LierneDockLayoutAdapter.SelectItem(previous, key) is not { } proposed)
        {
            return false;
        }

        await ApplyChangeAsync(new DockLayoutChange(DockAction.Activate, key, group.Key, previous, proposed));
        if (FindSplit(_layout, "split:bottom")?.Second is { } current &&
            FindItemGroup(current, key)?.ActiveKey == key)
        {
            RevealSidePanel(LierneToolRegion.Bottom);
            return true;
        }

        return false;
    }
}
