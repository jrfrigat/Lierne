namespace Lierne.Core.Tests;

/// <summary>Tests the pin and expansion state of the side and bottom regions.</summary>
public sealed class LierneSidePanelServiceTests
{
    [Fact]
    public void SetsTheBottomRegionWithoutCollapsingTheSides()
    {
        var panels = new LierneSidePanelService();
        panels.Set(LierneToolRegion.Left, pinned: true, collapsed: false);
        panels.Set(LierneToolRegion.Right, pinned: true, collapsed: false);

        panels.Set(LierneToolRegion.Bottom, pinned: true, collapsed: true);

        Assert.Equal(
            new LiernePanelState(150, Pinned: true, Collapsed: true),
            panels.Get(LierneToolRegion.Bottom));
        Assert.False(panels.Get(LierneToolRegion.Left).Collapsed);
        Assert.False(panels.Get(LierneToolRegion.Right).Collapsed);
    }

    [Fact]
    public void CollapsesTheOtherUnpinnedSideWhenASideBecomesUnpinned()
    {
        var panels = new LierneSidePanelService();
        panels.Set(LierneToolRegion.Right, pinned: false, collapsed: false);
        panels.Set(LierneToolRegion.Bottom, pinned: true, collapsed: false);

        panels.Set(LierneToolRegion.Left, pinned: false, collapsed: false);

        Assert.True(panels.Get(LierneToolRegion.Right).Collapsed);
        Assert.False(panels.Get(LierneToolRegion.Bottom).Collapsed);
    }
}
