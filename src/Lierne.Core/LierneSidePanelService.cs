namespace Lierne;

/// <summary>Controls the expansion and pinning of the tool regions in one workspace.</summary>
public sealed class LierneSidePanelService
{
    private static readonly LierneToolRegion[] Regions =
        [LierneToolRegion.Left, LierneToolRegion.Right, LierneToolRegion.Bottom];

    private readonly Dictionary<LierneToolRegion, LiernePanelState> _states = new()
    {
        [LierneToolRegion.Left] = new(270),
        [LierneToolRegion.Right] = new(280),
        [LierneToolRegion.Bottom] = new(150)
    };

    /// <summary>Raised when a region's pin or expansion state changes.</summary>
    public event Action? Changed;

    /// <summary>Returns the current state of a registered workspace region.</summary>
    public LiernePanelState Get(LierneToolRegion region) => _states[region];

    /// <summary>Changes the pin and expansion state of a panel region.</summary>
    /// <remarks>Only one unpinned expanded region - an auto-hide flyout - is open at a time:
    /// opening another flyout collapses the previous one back to its rail.</remarks>
    /// <param name="region">The left, right or bottom region.</param>
    /// <param name="pinned">Whether an expanded region reserves space in the workspace.</param>
    /// <param name="collapsed">Whether the region is reduced to its rail.</param>
    public void Set(LierneToolRegion region, bool pinned, bool collapsed)
    {
        if (!Enum.IsDefined(region))
        {
            throw new ArgumentOutOfRangeException(nameof(region));
        }

        var changed = false;
        if (!pinned && !collapsed)
        {
            foreach (var other in Regions)
            {
                if (other == region)
                {
                    continue;
                }

                var otherState = Get(other);
                if (!otherState.Pinned && !otherState.Collapsed)
                {
                    Store(other, otherState with { Collapsed = true });
                    changed = true;
                }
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
