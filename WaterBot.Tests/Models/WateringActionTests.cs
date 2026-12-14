using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Models;

public class WateringActionTests
{
    [Fact]
    public void Targets_KeepInputOrder()
    {
        var action = new WateringAction(
            new Point(0, 0),
            new[] { new Point(1, 0), new Point(2, 0), new Point(3, 0) },
            WateringAction.ActionType.Water);

        Assert.Equal(new[] { new Point(1, 0), new Point(2, 0), new Point(3, 0) }, action.Targets);
    }

    [Fact]
    public void Targets_AreCopied_SoLaterChangesToTheSourceDoNotLeakIn()
    {
        var source = new List<Point> { new(1, 0) };
        var action = new WateringAction(new Point(0, 0), source, WateringAction.ActionType.Water);

        source.Add(new Point(2, 0));

        Assert.Single(action.Targets);
    }

    [Fact]
    public void Slice_KeepsStandAndTypeAndTakesRange()
    {
        var action = new WateringAction(
            new Point(4, 4),
            new[] { new Point(3, 3), new Point(4, 3), new Point(5, 3) },
            WateringAction.ActionType.Water);

        var tail = action.Slice(1, 2);

        Assert.Equal(new Point(4, 4), tail.StandPosition);
        Assert.Equal(WateringAction.ActionType.Water, tail.Type);
        Assert.Equal(new[] { new Point(4, 3), new Point(5, 3) }, tail.Targets);
        Assert.Equal(3, action.Targets.Count);
    }
}
