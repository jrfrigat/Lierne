# Changelog

[Русский](CHANGELOG.ru.md)

## 0.8.7

### Changed

- Lierne now requires Flare 0.75.0 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.75.0 adds the optional `Flare.Components.Canvas` package with `FlareCanvasDataGrid`, restores the measured scroll-driven row window of `FlareDataGrid` on the shared `FlareVirtualizer<TItem>` engine with the new `IVirtualWindowJsService`, adds single-cell editing to `FlareDataGrid` (`DataGridEditMode.Cell`, `DataGridCellEdit<TItem>`, `OnCellSaved`/`OnCellCancelled`, `OnCellClick`), adds `VirtualizationMode` with `VirtualMode` to `FlareDataGrid`, `FlareList`, `FlareDataTree`, `FlareOptionList` (`FlareSelect`, `FlareMultiSelect`, `FlareCombobox`) and `FlareKanban`, and fixes the virtual window for streamed rows, resized columns and large `OverscanCount`. It also makes breaking changes: `IDataGridJsService` loses `InitVirtualWindowAsync`, `UpdateVirtualWindowItemSizeAsync` and `DisposeVirtualWindowAsync` (use `IVirtualWindowJsService`), `DataGridVirtualizationMode` is replaced by `VirtualizationMode`, and virtualization parameters are renamed (`FlareOptionList.Virtualize` to `Virtual`, `VirtualizeThreshold` to `VirtualThreshold`, `FlareKanban.VirtualItemSize` and `FlareDataGrid.VirtualItemSize` to `ItemSize`, `DataGridConfigResolver.ResolveVirtualItemSize` to `ResolveItemSize`). Across 0.74.2-0.74.3, Flare fixed the measured DataGrid window for rows of different heights and then returned simple client-side `FlareDataGrid` virtualization to Blazor `Virtualize` before 0.75.0 restored the measured window.

## 0.8.6

### Added

- Configure every main document tab group with `LierneDockOptions.Documents` and `LierneDocumentTabsOptions`: placement, visual variant, label rotation and per-group `IconSize`. Existing `LiernePanelTabsOptions` now also supports `IconSize` for expanded tool groups. `DocumentHeaderContent` receives `IsActive` and `IsPinned`, so a host can render active and pinned styling without dock CSS selectors, and the header updates when either state changes.
- Report a document view failure to the host with `ILierneViewErrorReporter`. Register one or more reporters and the shell error boundary shows a Report error button beside Try again; it passes the exception to every reporter, logs a reporter that throws without stopping the others, and stays disabled while a report is in progress.
- A document's `StatusIconColor` now draws the accent stripe of its active dock tab through `DockItem.AccentColor`, and the workspace updates only the dock items whose presentation changed.

### Changed

- Settings pages in `LierneSettingsHost` fill the settings content area, so a page whose root grows uses the remaining document height instead of stopping at its content.
- Lierne now requires Flare 0.74.1 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.74.1 adds node dragging to `FlareLikeC4` through the shared drag-and-drop and fixes its flow switching, empty flow selector and flow edge animation. Flare 0.74.0 adds `DockGroupTabs.IconSize`, dock state tokens (`DockTokens.CaptionBg`, `CaptionColor`, `CaptionActiveBg`, `CaptionActiveColor`, `OverlayBg`, `OverlayShadow`), `DockItem.AccentColor` with `DockTokens.TabAccentSize`, `SettingsTokens` and a full-height settings content column, `FlareColorPicker` `FullWidth`/`Typo`/`Mono`/`HideLabel`, `FlarePropertyGrid` `Size`/`NameColumnWidth` with `PropGridTokens`, `FlareTreeView.Size` and `FlareList.Size`, typed DataGrid columns (`FlareTypedColumn`, `DataGridColumn.ValueAccessor`, `DataGridColumnValue.For`) with a typed quick filter, a scroll-driven virtual DataGrid window sized from the theme row height, and a separate `Flare.Components.LikeC4` package; it also makes `TabsTokens.PanelPaddingBlock` themeable, moves tree and list rows to the full BodyLarge role, keeps explicit `FlareTreeItem` icon colors, applies `Class` and `Style` on `FlarePropertyGrid` and its items, re-renders `FlareColorPicker` when visual parameters change, ignores presses on interactive controls when starting a drag, and fixes composite `FlareColumn` sort and filter rules. Across 0.73.8-0.74.0, Flare also adds `DialogTokens.ContentActionsGap` and aligns menu item leading slots for checks, icons and submenus.

## 0.8.5

### Added

- `DocumentViewTabVariant.TextIndicator` renders document view tabs with a thin outer-edge indicator, neutral at rest and using the theme's hover and active indicator colors in every placement.

### Changed

- Lierne now requires Flare 0.73.7 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.73.7 fixes `TextIndicator` tabs and collapsed dock rails, lets a negative `ActiveIndex` leave a `BarOnly` `FlareTabs` with no selected tab, and adds `TabsTokens.HoverIndicatorColor` and optional `DialogTokens.MinHeight`. Across 0.73.3-0.73.7, Flare also moves `FlareTabs` and `FlareToolbar` reordering to its shared drag-and-drop model, adds dialog layout and toolbar sizing tokens, and fixes DataGrid column ordering and descriptor rerenders.

## 0.8.4

### Fixed

- The options document now stays open across restarts: Lierne restores it with the workspace like other persisted documents.

## 0.8.3

### Added

- Ask before closing a document with `ILierneDocumentCloseGuard`. Register one or more guards in the host; Lierne awaits them before closing a document from the tab close button, the tab context menu, a middle click, the side panel close action or any other dock close action, and a guard returning `false` keeps the document open. Repeated close requests while a guard is pending are ignored, and the close still finishes when a guard prompt changes the dock layout, for example by activating another document.

## 0.8.2

### Changed

- Lierne now requires Flare 0.73.2 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.73.2 lets `FlareDataGrid` select all loaded filtered cells with Ctrl+A and copy a range with column titles using Ctrl+Shift+C (Ctrl+C still copies without titles), makes grid select, copy and paste shortcuts work across keyboard layouts and leave text editors alone, and copies an HTML table alongside the unchanged tab-separated text when supported. `DataGridColumn` and `FlareColumn` gained `ExcludeFromCellSelection`, and the new `IDataGridJsService.InitShortcutsAsync` and `IFlareClipboard.CopyHtmlAsync` members have default implementations, so existing implementations keep compiling.

## 0.8.1

### Added

- Pin document tabs and group them on the chosen side of the main tab strip. Pinned documents, including those restored with the workspace, stay together at the start of the main area when new tabs open on the left and at the end when new tabs open on the right, and the tab shows a pin marker. `ILierneDocumentService.NewTabPlacement` reports the side used for new and pinned tabs (default `Right`), and `SetNewTabPlacement(LierneTabPlacement)` switches it and regroups the open main documents. Pinning or unpinning a main document with `SetPinned` moves it to the boundary of the pinned group on the configured side. `Reorder(IReadOnlyList<string>)` sets the order of the open documents and returns `lattice.document.invalid_order` unless every open document is named exactly once. Dragging a document tab in the main area syncs the new order to the document service, and moving a tab across the pinned boundary is refused for the current placement. The new `ILierneDocumentService` members have default implementations, so existing implementations keep compiling.

### Changed

- Lierne now requires Flare 0.73.1 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.73.1 closes a closable dock tab on a middle click when the press and release land on the same tab, honoring `CanClose` and `CanRequest`, and suppresses the browser's middle-click autoscroll over dock tabs.

## 0.8.0

### Added

- Reset settings from the Settings Reset page (`lattice.settings.reset`). The built-in sections restore declared plugin settings, command shortcuts and tool window visibility to their defaults; plugins contribute their own sections with `AddSettingsResetSection` and `SettingsResetSectionDescriptor`, and hosts drive the selected sections through `ISettingsResetService`, which runs them in order and stops at the first failure.
- Check for an extension point before contributing with `ILiernePluginBuilder.TryGetExtensionPoint<T>`. It returns `false` when the point is missing or is declared with another contract, instead of throwing like `GetExtensionPoint<T>`.

### Changed

- Lierne now requires Flare 0.73.0 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.73.0 adds `FlarePropertyGridItem.NameContent` for styled property names while `Name` stays the tooltip, lets drag hit testing pass only through elements marked `data-flare-drag-through` (the dock auto-hide dismissal backdrop carries it while other overlays block drops), and fixes drag hit testing for nested foreign drag groups and zones, for drop zones refused for the current drag (`CanDrop`, `Accepts`, `RefusedTargets`), and for drops under the auto-hide overlay dismissal backdrop.

## 0.7.0

### Added

- Customize the tab context menu with `TabContextMenuTemplate` on `LierneShell` or `LierneWorkspace`. With `UseTabContextMenu` enabled, the template receives a `LierneTabContext` with the document shown by the tab (or `null` for a tool window), the tab key and item, the Flare dock context (`Dock`, whose `Group` is the tab's dock group), `CanClose`/`CanSplit`, `CloseAsync` and `SplitAsync(DockAxis)`. Without a template the default tab actions stay.
- Split the main area into multiple document tab groups. Main-area groups created by moving or splitting document tabs are preserved when documents open, change or close; documents can move between main groups, empty groups are pruned, and selection and tab titles stay coherent.
- Show and search the keyboard context of a command in the Commands settings page. `LierneCommandSetting` accepts an optional `Context`; the page shows a localized Context column and matches it in search.
- Close the active panel item from the side and bottom panel captions. `LierneSidePanelContext` exposes `CanClose` and `Close`, and the default captions show a close button next to pin.

### Changed

- Lierne now requires Flare 0.72.0 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.72.0 makes the `FlareDockWorkspace` tab context menu customizable through `TabContextMenuTemplate` and `DockTabContext`, lets a dock tab start a drag from anywhere on the tab, marks the focused dock group with `data-flare-dock-focused` on its caption, tabs and pane, lets a `FlareTreeView` supply drag sources to an enclosing `FlareDragContext` (`ExternalDrag`, `ExternalDragGroup` and Alt+Arrow keyboard moves), resolves groups of nested drag contexts against the nearest enclosing context that declares them, reports pointer drop coordinates in `FlareDropEventArgs.ClientX`/`ClientY` (`null` for keyboard moves), and refreshes the Fluent UI SVG icon catalog from package 5.1.0 with the size-20-only `PlugConnectedAdd` and `PlugConnectedCheckmark` icons without removing existing icons.
- Commands settings rows share one height even when a command has no editable shortcut.

### Fixed

- Showing an already visible tool window selects its tab in the bottom or side dock, reveals the region including a collapsed panel, and repaints the dock after activation.
- Panel tabs no longer show a close button; the close action is available on the panel caption. Document tabs keep their close action.

### Breaking changes

- `LierneCommandSetting` gained an optional `Context` parameter at the end of its positional record. Existing source calls with six arguments still compile; precompiled consumers and six-value deconstructions must be rebuilt or updated.

## 0.6.1

### Changed

- Lierne now requires Flare 0.71.0 or later. Update any Flare packages pinned to earlier versions in the host. The update persists user-resized column widths in `FlareDataGrid` state and clears a saved width on double-click, adds `FlareTextArea.FillHeight`, renders `FlareLazy` content immediately under static SSR, fixes `ColumnDefinitions` resize handles, persisted `PageSize` and the resize/reorder interaction in `FlareDataGrid`, and opens `FlareDrawer`, the `FlareLayout` drawer scrim and `FlareOverlay` in the browser top layer so an ancestor with containment no longer clips or confines them. `IDataGridJsService.InitResizeHandlesAsync` now takes a `DotNetObjectReference`, so a host that implements the interface must update it.

## 0.6.0

### Added

- Look up a composed document type or tool window directly with `LiernePluginCatalog.DocumentFor(DocumentTypeId)` and `ToolWindowFor(ToolWindowId)`. The catalog builds both indexes once, and the dock, tab icons and panel rendering use them instead of scanning the descriptor lists.

### Changed

- Lierne now requires Flare 0.70.0 or later. Update any Flare packages pinned to earlier versions in the host. Flare 0.70.0 is a caching release: `FlareDataGrid`, `FlareSelect`, `FlareMultiSelect`, `FlareCombobox`, `FlareDockWorkspace`, tab overflow, `FlareGantt`, `FlareIcon` and `FlareIconView` reuse their projections, measured state and render fragments between renders, and a collection edited in place must be replaced with a new reference for the grid, the select family, the Gantt and the dock. Lierne now keeps the dock's item array, side-panel descriptors and dock delegates stable while the state did not change and replaces them when it did. The release also fixes a Gantt that kept a stale virtualized axis after `Virtualize` was turned off.
- Document payload edits update only the document host instead of re-rendering the whole workspace and rebuilding its dock model. Workspace saves are coalesced over a quiet window and flushed on dispose, and only changed payloads are serialized. Command presentations refresh in one batch per change instead of once per surface element, shortcut bindings are indexed by command, and the command palette filters a cached command list. A restored workspace applies tool visibility and panel placements in one batch and builds its dock model once. Settings writes are coalesced, identical preference snapshots are skipped, and the Commands settings page caches its command catalog, shortcut index and filtered rows.
- Saving a document no longer raises a tab-strip render when nothing visible changed.

### Fixed

- A document view that throws while rendering now shows a localized, retryable error inside its pane instead of leaving the previous DOM behind and a pane that no longer responds. The rest of the layout keeps working, and retrying restores the view.

### Breaking changes

- `ICommandPresentationService` gained the `Refreshed` event, raised once after a batch refresh. A custom implementation of the service must raise it so command surfaces re-read their cached presentations; consumers of the interface are unaffected.

## 0.5.3

### Changed

- Lierne now requires Flare 0.69.0 or later. Update any Flare packages pinned to earlier versions in the host. The update adds the shared size context and one height ladder across controls, size steps and row states for `FlareTable` and `FlareDataGrid`, and themeable DataGrid row and header heights; it moves the bundled themes' palette-facing colours into palettes, so a host palette now recolours dialogs, app bars, cards, alerts, tabs and selected rows without a manual override; it makes the default tab themeable through `TabsTokens.TabRadius`, `TabsTokens.ActiveBg` and the indicator tokens, adds the `TabsVariant.TextIndicator` rail tab, built-in `FlareCaptionButton` glyphs, a splitter grip hover colour and resizable unpinned side and bottom dock panels; and it fixes a hidden dock tab strip offsetting its body, the hover state of an open menu activator, a DataGrid filter popup that disappeared when resized, and a spurious scrollbar from checkbox and radio state halos. `PageHeaderTokens.EyebrowTextTransform` is now optional, and the DataGrid row and header height tokens default to `auto`, so a theme that sets neither keeps its previous look.

### Fixed

- The host tab close action is sized from `--flare-tabs-close-size` and `--flare-tabs-close-icon-size`, so it matches Flare's own tab close control instead of keeping the default `Xs` icon-button box.

## 0.5.2

### Changed

- Lierne now requires Flare 0.67.0 or later. Update any Flare packages pinned to earlier versions in the host. The update caps the height of the dropdowns in `FlareSelect`, `FlareMultiSelect`, `FlareCombobox` and `FlareTagField`, of the menus on the menu-bearing controls, and of the DataGrid menus and pickers, and lets the select-family fields and `FlarePopup` be resized by the user; it adds `FlareMenuButton`, icon-button width and selected states, the shared required indicator and dialog icon and fill-height options; it grows the token surface of the component families and moves the IDE chrome's literals onto `--flare-ide-*` tokens; and it fixes menu height forwarding, the snackbar visibility limit, select clearing and app-bar layout. A theme built with `new DesignTokens` must now set the `MenuButton` and `Divider` groups, `DataGridTokens.ColumnPickerMaxHeight` is required, `FlareAppBar` rests flat by default (`Elevation="4"` restores the old shadow), and `flare-split-btn--open` is now `flare-menu-button--open`.
- Updated Microsoft.SourceLink.GitHub to 11.0.101, Microsoft.Extensions.DependencyInjection to 11.0.1, Microsoft.Testing.Extensions.TrxReport to 2.5.3 and xunit.v3 to 4.0.4. The restored package graph has no known vulnerable packages.

### Fixed

- The command palette moves focus into its search field when it opens, so Escape closes it and the arrow and Enter keys reach the list; it filters while the user types instead of waiting for the field to lose focus, and a click outside the panel closes it. Hosts can supply a pre-localized `CommandPresentation.TitleText` or `DescriptionText`, which the palette prefers over the catalog string.

## 0.5.1

### Changed

- Lierne now requires Flare 0.66.1 or later. Update any Flare packages pinned to earlier versions in the host. The update fixes dialogs that opened clipped inside `FlareLazy` or another ancestor with CSS containment: dialogs, message boxes, confirmations and the shortcuts help now open in the browser's top layer, and the shortcuts help keeps the keyboard — Tab stays inside it and Escape closes only the help when a dialog is open underneath.

## 0.5.0

### Added

- Route errors from the built-in settings surfaces to the application's diagnostics. Register `ILierneSettingsErrorHandler` to receive a `LierneSettingsError` with the source, stable code, localized message and details from the settings document, the Commands page and the Import/Export panel; return `true` when the error was presented, and Lierne suppresses its inline message. Without a handler the inline presentation stays.
- Place a document view tab strip on the left or right as well as the top or bottom, and choose the tab treatment and label rotation for each group with `DocumentViewTabsLayout.Variant` and `Rotation`.
- Supply the trailing content of a document view tab strip from the host with `LierneShell.DocumentViewTabsEnd` or `LierneWorkspace.DocumentViewTabsEnd`. The template receives a `LierneDocumentViewGroupContext` with the group, the available views and an `Open` callback. Without a template Lierne keeps its add-view menu.
- Let a document type own its contributed views with `DocumentDescriptor.OwnsViews`. Lierne renders the document component instead of arranging the views, and `ViewLayoutFactory` supplies the active layout from the current document service scope. Split shares, group selections and additional views stay part of the document state.

### Changed

- Lierne now requires Flare 0.66.0 or later. Update any Flare packages pinned to earlier versions in the host. In Fluent UI 2 and Visual Studio an ordinary `FlareButton` now follows the theme's neutral style (`Variant="Filled"` keeps the filled look), and ordinary IDE commands use neutral theme colours; set an explicit `Variant`, `Color` or `IconColor` where the previous appearance is required.

### Fixed

- A bottom document view tab strip no longer leaves an extra white band above the tabs, and its add-view button follows the last visible tab instead of staying at the far edge.

## 0.4.0

### Added

- Collapse the bottom dock into a tab strip below the workspace. `EnableBottomPanel` adds pin and collapse controls. Selecting a rail tab opens the dock in its current pin state. The unpinned dock opens above the rail and closes on Escape, a click outside or opening another unpinned panel. With unpinned tabs hidden, the rail serves as the only tab strip. `BottomPanelCaption` and `BottomPanelRail` customize the header and strip. The workspace remembers the pin state and selected tool.
- Configure the dock layout and tab presentation per panel with `LierneDockOptions`. `LierneDockLayout` chooses whether the bottom dock spans the full width or sits between the side docks, and `LiernePanelTabsOptions` on `Left`, `Right` and `Bottom` sets the placement, pinned and collapsed tab variants, and label rotation. The options reuse the Flare tab types, so a host can move a panel's tabs to any edge in any visual variant, and custom rail templates receive the same values through `LierneSidePanelContext`.

### Changed

- Lierne now requires Flare 0.65.1 or later. Update any Flare packages pinned to earlier versions in the host. The default bottom rail uses the Flare tab strip with keyboard navigation.

### Fixed

- An open bottom overlay covers the parts of the side rails it overlaps. The uncovered parts remain clickable.

### Breaking changes

- Replace `LierneShell.SideTabStripPlacement` with `DockOptions`. Use Flare's `TabsPlacement`, `TabsVariant` and `TabLabelRotation` to configure each dock group.

## 0.3.0

### Added

- Search commands in Settings by ID or keyboard shortcut. Each command shows its ID.
- Choose which settings sections to export, and preview and select sections before importing. Declarative plugin settings participate automatically, and plugins can supply asynchronous callbacks for settings stored elsewhere.
- Hosts can enable side panels that pin beside the editor, collapse to a rail, or open over the workspace. Hosts can place the tab strip at the top or bottom, hide tabs in unpinned panels, and customize captions, actions, and the rail. A custom rail can open individual tools and documents.

### Changed

- Lierne now requires `Flare.Components.IDE` 0.64.0 or later. Update any Flare packages pinned to older versions in the host.

### Breaking changes

- `AddLierne` now lives in the `Lierne` package and registers Flare and the theme instances passed in `LierneHostOptions`, so a host no longer calls `AddFlare`, `AddFlareTheme`, `AddFlareIde` or `AddLierneComponents` separately. The previous Core entry point is now `AddLierneCore`.

## 0.2.0

### Added

- Search all plugin commands in Settings, including commands without an assigned shortcut. Hosts can list commands they register separately via `ILierneCommandSettingsSource`.
- Open additional document views from the tab bar when `DocumentViewTabsLayout.ShowAdditionalViewsMenu` is enabled.
- Open dock tab actions from a context menu when the host enables `LierneShell.UseTabContextMenu`.

### Changed

- Plugin settings use `FlareSettings`, with searchable categories and a resizable navigation pane.
- Side dock groups shorten tab labels to fit and switch to icons in narrow spaces. The leading icon serves as the drag handle.
- Lierne now requires `Flare.Components.IDE` 0.62.0 or later. Update any Flare packages pinned to older versions in the host.

### Fixed

- Removed gaps between the rows of the IDE shell.

## 0.1.1

- Updated Flare to 0.61.1.
- Updated dock tab selection and markers without rebuilding the workspace layout.

## 0.1.0

- First NuGet release of `Lierne`, `Lierne.Abstractions` and `Lierne.Core` for .NET 11.
- Added plugin composition for documents, tool windows, commands and settings, with a Flare-based IDE shell and workspace persistence.
