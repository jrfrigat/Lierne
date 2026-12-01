# Changelog

[Русский](CHANGELOG.ru.md)

## Unreleased

### Added

- Collapse the bottom dock into a tab strip below the workspace. `EnableBottomPanel` adds pin and collapse controls to the bottom header and draws the bottom tabs at the lower edge. Selecting a rail tab opens the dock without changing its pin state: an unpinned dock opens as an overlay above the rail and closes on Escape or a click outside, while pinning it keeps it docked. The dock spans the full shell width below the side regions, so the side rails end above it, and while it is unpinned its rail is the only tab strip: the pane's own tabs appear only when the dock is pinned. `BottomPanelCaption` and `BottomPanelRail` replace the default header and strip, and the pin and collapse state is saved with the workspace.
- Configure the dock layout and tab presentation per panel with `LierneDockOptions`. `LierneDockLayout` chooses whether the bottom dock spans the full width or sits between the side docks, and `LiernePanelTabsOptions` on `Left`, `Right` and `Bottom` sets the placement, pinned and collapsed tab variants, and label rotation. The options reuse the Flare tab types, so a host can move a panel's tabs to any edge in any visual variant, and custom rail templates receive the same values through `LierneSidePanelContext`.

### Breaking changes

- `LierneShell.SideTabStripPlacement` is removed; pass `DockOptions` instead. The Lierne `TabStripPlacement` type is gone, and dock tabs take Flare's `TabsPlacement`, `TabsVariant` and `TabLabelRotation` per group.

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
