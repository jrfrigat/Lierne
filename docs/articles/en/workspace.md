# Customize and persist a workspace

[Русский](../ru/workspace.md)

`LierneShell` composes the IDE from the plugin catalog: a command bar, a dockable workspace,
a status bar, a command palette and a notification host. Use the start page or the standard shell
slots when the application needs its own content. A plugin can contribute a toolbar, a status bar
item, or a component for a supported slot.

The workspace maps documents and tool windows to `FlareDockWorkspace`. Users can move tabs, split
groups, reorder and resize them; Lierne accepts the change and updates the document and panel
services. Lierne requires Flare 0.74.1 or later; a middle click closes a closable dock tab.

## Compose the shell

`LierneShellOptions` turns individual surfaces on or off. The `CommandBarContent`,
`WorkspaceContent`, `CommandPaletteContent` and `NotificationsContent` parameters replace a surface
with application markup. A host can therefore keep the Lierne workspace but supply its own chrome,
or use `LierneCommandBar`, `LierneWorkspace`, `LierneStatusBar`, `LierneCommandPalette` and
`LierneNotificationHost` separately.

```razor
<LierneShell Options="@(new LierneShellOptions { ShowRibbon = false })">
    <StatusBar>Custom status</StatusBar>
</LierneShell>
```

## Limit dock drop zones

Set `DropZones` on `LierneShell` or `LierneWorkspace` to the `DockDropZones` flags the host offers.
For example, keeping only the center and horizontal edges removes the vertical split targets.

```razor
<LierneShell DropZones="@(DockDropZones.Into | DockDropZones.Start | DockDropZones.End)" />
```

## Hide the drop guide

Set `ShowDropGuide="false"` on `LierneShell` or `LierneWorkspace` to keep the drop zones active
without Flare's base highlight. The host can present its own guide.

```razor
<LierneShell ShowDropGuide="false" />
```

## Customize document tabs

Supply a single `DocumentHeaderContent` template for the center, left, and right regions.
The template receives the current document, localized title and tab state through `IsActive` and
`IsPinned`. `IsActive` is true for the selected tab in its dock group, and `IsPinned` matches
`Document.Pinned`. Lierne rerenders the header when activation or pin state changes, so host styling
does not need dock CSS selectors. The tab keeps its accessible name and controls.

```razor
@using Flare.Components
@using Flare.Icons
@using Lierne

<LierneShell>
    <DocumentHeaderContent Context="tab">
        @if (tab.IsPinned)
        {
            <FlareIconView Value="@FlareIcons.PushPin" />
        }
        <span class="@(tab.IsActive ? "active-document" : null)">@tab.Title</span>
    </DocumentHeaderContent>
</LierneShell>
```

Lierne uses the same template in the workspace tab header for the center, left and right docks.
The tab keeps its accessible name and close control.

Set a document's `StatusIconColor` with `ILierneDocumentService.SetStatusIcon` to show it as the
accent stripe of the document's active dock tab: Lierne passes the color to `DockItem.AccentColor`
and rebuilds only the dock items whose presentation changed.

## Report document view failures

A failing document view stays inside its panel with a retry action. Register one or more
`ILierneViewErrorReporter` services to let the user send the exception from the error boundary:
the boundary shows a **Report error** button that awaits every reporter with the exception. A
reporter that throws is logged and does not stop the others, and the button is disabled while a
report is in progress.

```csharp
services.AddScoped<ILierneViewErrorReporter, TelemetryErrorReporter>();
```

## Customize the tab context menu

Set `UseTabContextMenu` on `LierneShell` or `LierneWorkspace` to move tab actions from the ends of
tab strips into a menu opened from a tab with right-click, the context-menu key or Shift+F10.
Supply `TabContextMenuTemplate` to replace the default menu entries. The template receives a
`LierneTabContext` with the document shown by the tab (`Document`, or `null` for a tool window),
the tab key and item (`Key`, `Item`), the Flare `DockTabContext` (`Dock`, whose `Group` is the tab's
dock group), `CanClose` and `CanSplit`, and the `CloseAsync()` and `SplitAsync(DockAxis)` actions.

```razor
@using Flare.Components
@using Flare.Components.IDE
@using Lierne

<LierneShell UseTabContextMenu>
    <TabContextMenuTemplate Context="tab">
        <FlareMenuItem OnClick="tab.CloseAsync" Disabled="@(!tab.CanClose)">Close</FlareMenuItem>
        <FlareMenuItem OnClick="@(() => tab.SplitAsync(DockAxis.Horizontal))"
                       Disabled="@(!tab.CanSplit)">Split right</FlareMenuItem>
    </TabContextMenuTemplate>
</LierneShell>
```

## Group documents in the main area

Moving or splitting a document tab in the main area creates another main document group. Lierne
keeps those main-area splits when documents open, change or close, lets a document move between
main groups, and removes a group once it has no tabs left. Selection and tab titles follow the
document groups.

## Pin document tabs

Pin a document tab to keep it in a group on the chosen side of the main tab strip; the tab shows a
pin marker. `ILierneDocumentService.NewTabPlacement` reports the side used for new and pinned tabs
and `SetNewTabPlacement` switches it: with `LierneTabPlacement.Left` pinned tabs stay at the start
of the main strip and new tabs appear after them, while with `LierneTabPlacement.Right` (the
default) pinned tabs stay at the end and new tabs appear before them. Pinning or unpinning a main
document with `SetPinned` moves it to the boundary of the pinned group on the configured side.
Dragging a tab within the main area syncs the document order through
`Reorder(IReadOnlyList<string>)`, which takes every open document instance id exactly once and
returns `lattice.document.invalid_order` otherwise. Moving a tab across the pinned boundary of the
main area is refused for the current placement.

## Ask before closing a document

Register one or more `ILierneDocumentCloseGuard` implementations to confirm closing a document, for
example when it has unsaved changes. Lierne awaits the guards before closing a document from the tab
close button, the tab context menu, a middle click, a side panel close action or any other dock
close action; returning `false` keeps the document open. While a guard is pending, repeated close
requests for the same document are ignored. If a guard prompt changes the workspace layout, for
example by activating another document, the requested document still closes.

```csharp
using Lierne;
using Microsoft.Extensions.DependencyInjection;

services.AddScoped<ILierneDocumentCloseGuard, UnsavedChangesCloseGuard>();
```

## Collapse the tool regions

Set `EnableSidePanels` to pin, collapse and overlay the left and right regions. Set
`EnableBottomPanel` to give the bottom region the same controls: its header carries pin and
collapse buttons, its tabs are drawn at the bottom edge, and a collapsed bottom dock leaves a
compact tab strip with the visible bottom tools.

```razor
@using Flare.Components

@code {
    private readonly LierneDockOptions dockOptions = new(
        LierneDockLayout.BottomFullWidth,
        new LiernePanelTabsOptions(TabsPlacement.Bottom),
        new LiernePanelTabsOptions(TabsPlacement.Bottom),
        new LiernePanelTabsOptions(TabsPlacement.Bottom))
    {
        Documents = new LierneDocumentTabsOptions(TabsPlacement.Top, TabsVariant.Outlined)
        {
            IconSize = "0.875rem"
        }
    };
}

<LierneShell EnableSidePanels
             EnableBottomPanel
             DockOptions="@dockOptions" />
```

Choosing a tab in the collapsed strip opens the dock and activates that tool without changing its
pin state: an unpinned bottom dock opens as an overlay above the rail and closes on Escape or a
click outside, while a pinned one stays docked. The bottom dock spans the full shell width below the
side regions, so the side rails end above it, and while the dock is unpinned the rail is its only
tab strip: the tabs along the bottom edge of the pane appear only when the dock is pinned.
`DockOptions` configures each panel independently: `LierneDockLayout` chooses whether the bottom
dock spans the full width or sits between the side docks, and `LiernePanelTabsOptions` on `Left`,
`Right` and `Bottom` sets the pinned tab placement (`TabsPlacement`), the visual variants of the
pinned strip and the collapsed rail (`TabsVariant`), the label rotation (`TabLabelRotation`) and an
optional `IconSize` for the expanded tool group. The `Documents` property configures every main
document group, including groups created by splitting the main area, with
`LierneDocumentTabsOptions.Placement`, `Variant`, `Rotation` and `IconSize`. When `Documents` is
omitted, main groups keep Flare's top placement, default variant and no label rotation or icon
override. A null `IconSize` uses the theme's shared tab icon role. The rail context exposes
`Placement`, `Variant` and `Rotation` to custom rail templates.
`BottomPanelCaption` replaces the default header and `BottomPanelRail` replaces the default strip;
both receive a `LierneSidePanelContext` whose `Items` lists the bottom tools in dock order. The pin
and collapse state is saved with the workspace, and `ShowBottomPanel` keeps controlling the host
bottom surface independently. `EnableBottomPanel` does not change the side regions, and
`EnableSidePanels` does not change the bottom region. The default side and bottom captions show a
close button next to pin when the active panel item can be closed; `LierneSidePanelContext` exposes
`CanClose` and `Close` to custom captions and actions. Panel tabs no longer carry a close button,
while document tabs keep theirs. Calling `Show` for an already visible tool window selects its tab
in its dock and reveals the region.

## Choose storage

Register storage to restore preferences, keyboard shortcuts, panel layout and open documents.
`LierneWorkspace` restores saved state when it becomes interactive and applies saved panel
placements.

For a browser host, use a stable key for the app. Data stays in local storage for the current
browser and origin.

```csharp
services.AddLierneBrowserStateStorage("my-ide");
```

For a desktop or Blazor Hybrid host, register file storage in the application's data directory.

```csharp
using Lierne;
using Microsoft.Extensions.DependencyInjection;

var stateDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "MyIde");

services.AddScoped<ILierneStateStorage>(_ => new LierneFileStateStorage(stateDirectory));
```

Preferences and workspace state are separate versioned JSON sections. Preferences contain
setting overrides and keyboard shortcuts. The workspace contains tool visibility, panel layout,
document positions and selection, the selected view of each document view group and the share of
each document split. `LierneFileStateStorage` replaces each file atomically. A host can implement
`ILierneStateStorage` for a different store.

## Restore document content

A document type is eligible for restore by default. Set `Persistent: false` on a document
descriptor to exclude it. A document with a non-null payload needs a `StateCodec` on its descriptor.
Use a stable type ID and keep the codec able to read the previously saved payload versions.

For a text payload, assign a codec like the one in the sample to
`DocumentDescriptor.StateCodec`.

```csharp
new LierneDocumentStateCodec(
    1,
    payload => JsonSerializer.SerializeToElement(payload as string),
    (version, payload) => version == 1
        ? payload.GetString()
        : throw new JsonException("Unsupported note payload version."))
```

When content changes, call `Context.Documents.SetPayload(Context.Document.Id, newValue)` from
the document component. The shell can combine rapid updates into one save. To wait for pending
writes during an explicit shutdown or handoff, call `LierneStatePersistence.FlushAsync()`.

The workspace reader skips a document if its type is absent or its codec cannot read the
payload. A host can register `LierneStateMigration` to upgrade an older preferences or workspace
section. An unsupported section version remains in storage.
