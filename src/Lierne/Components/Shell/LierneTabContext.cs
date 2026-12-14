using Flare.Components.IDE;

namespace Lierne;

/// <summary>Describes the workspace tab whose context menu is open.</summary>
/// <param name="Document">The document shown by the tab, or <see langword="null"/> for a tool window.</param>
/// <param name="Dock">The dock context that invokes the workspace actions.</param>
public sealed record LierneTabContext(LierneDocumentInstance? Document, DockTabContext Dock)
{
    /// <summary>Gets the catalog key of the tab.</summary>
    public string Key => Dock.Key;

    /// <summary>Gets the tab presentation entry.</summary>
    public DockItem Item => Dock.Item;

    /// <summary>Gets whether the workspace currently offers closing this tab.</summary>
    public bool CanClose => Dock.CanClose;

    /// <summary>Gets whether the workspace currently offers splitting this tab into a new group.</summary>
    public bool CanSplit => Dock.CanSplit;

    /// <summary>Closes the tab.</summary>
    public Task CloseAsync() => Dock.CloseAsync();

    /// <summary>Moves the tab into a new group beside its current group.</summary>
    /// <param name="axis">The axis of the new split.</param>
    public Task SplitAsync(DockAxis axis) => Dock.SplitAsync(axis);
}
