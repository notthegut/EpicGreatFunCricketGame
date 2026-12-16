using Cricket.Core;
using NUnit.Framework;

public class CareerTests
{
    [Test] public void ThreeWinsPromote()
    {
        var c = new Career();
        c.Record(true); c.Record(true); c.Record(true);
        Assert.AreEqual(1, c.Tier);
    }

    [Test] public void SeasonResetsWhenPromotionIsImpossible()
    {
        var c = new Career();
        c.Record(false); c.Record(false); c.Record(false);
        Assert.AreEqual(0, c.Tier);
        Assert.AreEqual(2, c.Season);
        Assert.AreEqual(0, c.Played);
    }

    [Test] public void TopTierWinsATitle()
    {
        var c = new Career { Tier = 3 };
        c.Record(true); c.Record(true); c.Record(true);
        Assert.AreEqual(3, c.Tier);
        Assert.AreEqual(1, c.Titles);
    }
}
