namespace Lierne;

/// <summary>Controls the expansion and pinning of the side regions in one workspace.</summary>
public sealed class LierneSidePanelService
{
    private readonly Dictionary<LierneToolRegion, LiernePanelState> _states = new()
    {
        [LierneToolRegion.Left] = new(270),
        [LierneToolRegion.Right] = new(280),
        [LierneToolRegion.Bottom] = new(150)
    };

    /// <summary>Raised when the side regions' pin or expansion state changes.</summary>
    public event Action? Changed;

    /// <summary>Returns the current state of a registered workspace region.</summary>
    public LiernePanelState Get(LierneToolRegion region) => _states[region];

    /// <summary>Changes the pin and expansion state of a side region.</summary>
    /// <param name="region">The left or right region.</param>
    /// <param name="pinned">Whether an expanded region reserves space in the workspace.</param>
    /// <param name="collapsed">Whether the region is reduced to its rail.</param>
    public void Set(LierneToolRegion region, bool pinned, bool collapsed)
    {
        if (region is not (LierneToolRegion.Left or LierneToolRegion.Right))
        {
            throw new ArgumentOutOfRangeException(nameof(region));
        }

        var changed = false;
        if (!pinned && !collapsed)
        {
            var other = region == LierneToolRegion.Left ? LierneToolRegion.Right : LierneToolRegion.Left;
            var otherState = Get(other);
            if (!otherState.Pinned && !otherState.Collapsed)
            {
                Store(other, otherState with { Collapsed = true });
                changed = true;
            }
        }

        var current = Get(region);
        if (current.Pinned != pinned || current.Collapsed != collapsed)
        {
            Store(region, current with { Pinned = pinned, Collapsed = collapsed });
            changed = true;
        }

        if (changed)
        {
            NotifyChanged();
        }
    }

    internal IReadOnlyDictionary<LierneToolRegion, LiernePanelState> States => _states;

    internal void Store(LierneToolRegion region, LiernePanelState state) => _states[region] = state;

    internal void NotifyChanged() => Changed?.Invoke();
}
