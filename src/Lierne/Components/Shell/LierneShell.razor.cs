using Flare.Components.IDE;
using Microsoft.AspNetCore.Components;

namespace Lierne;

/// <summary>Composes the optional Lierne surfaces into one IDE shell.</summary>
public partial class LierneShell : IDisposable
{
    [Inject] private ILierneLocalizer Localizer { get; set; } = default!;

    /// <summary>Gets or sets the title of the ribbon tab used when no toolbar is contributed.</summary>
    [Parameter]
    public string RibbonTitle { get; set; } = "Home";

    /// <summary>Gets or sets the host menu bar content.</summary>
    [Parameter]
    public RenderFragment? MenuBar { get; set; }

    /// <summary>Gets or sets the host status bar content.</summary>
    [Parameter]
    public RenderFragment? StatusBar { get; set; }

    /// <summary>Gets or sets the host bottom surface.</summary>
    [Parameter]
    public RenderFragment? BottomPanel { get; set; }

    /// <summary>Gets or sets the content shown when no document is active.</summary>
    [Parameter]
    public RenderFragment? StartContent { get; set; }

    /// <summary>Replaces the visible title of each document tab.</summary>
    [Parameter]
    public RenderFragment<LierneDocumentHeaderContext>? DocumentHeaderContent { get; set; }

    /// <summary>Gets or sets the host template for the trailing content of document view tab strips.</summary>
    [Parameter]
    public RenderFragment<LierneDocumentViewGroupContext>? DocumentViewTabsEnd { get; set; }

    /// <summary>Gets or sets which surfaces the shell composes.</summary>
    [Parameter]
    public LierneShellOptions Options { get; set; } = new();

    /// <summary>Gets or sets the body regions the workspace dock offers as drop targets.</summary>
    [Parameter]
    public DockDropZones DropZones { get; set; } = DockDropZones.All;

    /// <summary>Gets or sets whether the base drop guide is painted while a tab is dragged.</summary>
    [Parameter]
    public bool ShowDropGuide { get; set; } = true;

    /// <summary>Gets or sets whether workspace tabs offer their actions in a context menu.</summary>
    [Parameter]
    public bool UseTabContextMenu { get; set; }

    /// <summary>Gets or sets a host template that replaces the contents of the tab context menu.</summary>
    [Parameter]
    public RenderFragment<LierneTabContext>? TabContextMenuTemplate { get; set; }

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

    /// <summary>Gets or sets a host command bar that replaces <see cref="LierneCommandBar"/>.</summary>
    [Parameter]
    public RenderFragment? CommandBarContent { get; set; }

    /// <summary>Gets or sets a host workspace that replaces <see cref="LierneWorkspace"/>.</summary>
    [Parameter]
    public RenderFragment? WorkspaceContent { get; set; }

    /// <summary>Gets or sets a host command palette that replaces <see cref="LierneCommandPalette"/>.</summary>
    [Parameter]
    public RenderFragment? CommandPaletteContent { get; set; }

    /// <summary>Gets or sets a host notification surface that replaces <see cref="LierneNotificationHost"/>.</summary>
    [Parameter]
    public RenderFragment? NotificationsContent { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() => Localizer.Changed += OnLocalizerChanged;

    /// <inheritdoc />
    public void Dispose() => Localizer.Changed -= OnLocalizerChanged;

    private void OnLocalizerChanged() => _ = InvokeAsync(StateHasChanged);
}
