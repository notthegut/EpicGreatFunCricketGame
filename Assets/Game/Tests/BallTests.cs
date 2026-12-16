using System;
using Cricket.Core;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

public class BallTests
{
    static Delivery Straight() => new Delivery(BallType.Pace, -0.05f, 2.5f);
    static Swing Perfect(Delivery d, float aim = 0, bool loft = false) => new Swing {
        Played = true, BatterX = d.At(d.TimeAtZ(Delivery.ContactZ)).x - Batting.BatOffset, Foot = 1, Aim = aim, Loft = loft };

    [Test] public void EveryTypePitchesWhereAimed()
    {
        foreach (BallType t in Enum.GetValues(typeof(BallType)))
        {
            var d = new Delivery(t, 0.2f, 6f);
            var p = d.At(d.BounceTime);
            Assert.AreEqual(0.2f, p.x, 0.01f, t.ToString());
            Assert.AreEqual(6f, p.z, 0.05f, t.ToString());
            Assert.AreEqual(0f, p.y, 0.02f, t.ToString());
        }
    }

    [Test] public void SpinTurnsOppositeWays()
    {
        var off = new Delivery(BallType.OffBreak, 0, 5); var leg = new Delivery(BallType.LegBreak, 0, 5);
        float Delta(Delivery d) => d.At(d.BounceTime + 0.2f).x - d.At(d.BounceTime).x;
        Assert.Less(Delta(off), Delta(leg));
    }

    [Test] public void PerfectTimingIsPerfect()
    {
        var d = Straight();
        Assert.AreEqual(ContactKind.Perfect, Batting.Contact(d, Perfect(d), new Random(1)).Kind);
    }

    [Test] public void WildTimingMisses()
    {
        var d = Straight(); var s = Perfect(d); s.TimingError = 0.5f;
        Assert.AreEqual(ContactKind.Miss, Batting.Contact(d, s, new Random(1)).Kind);
    }

    [Test] public void SlightlyLateEdges()
    {
        var d = Straight(); var s = Perfect(d); s.TimingError = 0.16f;
        Assert.AreEqual(ContactKind.Edge, Batting.Contact(d, s, new Random(1)).Kind);
    }

    [Test] public void MissedStraightBallBowlsYou()
    {
        var d = new Delivery(BallType.Yorker, 0f, 0.7f);
        Assert.AreEqual(Dismissal.Bowled, Batting.NoContact(d, -0.9f).Out);
    }

    [Test] public void PadInFrontIsLbw()
    {
        var d = new Delivery(BallType.Yorker, 0f, 0.7f);
        Assert.AreEqual(Dismissal.LBW, Batting.NoContact(d, d.At(d.TimeAtZ(Delivery.ContactZ)).x).Out);
    }

    [Test] public void FarOutsideIsWide()
    {
        var d = new Delivery(BallType.Pace, 1.6f, 4f);
        Assert.AreEqual(Extra.Wide, Batting.NoContact(d, -0.4f).Extra);
    }

    [Test] public void BigLoftIsSix()
    {
        var f = Fielding.Resolve(new Shot { Speed = 34, Elevation = 38 }, Fielding.Placement(0), 0, new Random(1));
        Assert.AreEqual(6, f.Result.Runs);
    }

    [Test] public void SkiedToAFielderCanBeCaught()
    {
        var fielders = new[] { Fielding.At(0, 40) };
        float speed = Mathf.Sqrt(40 / 0.82f * 9.81f / Mathf.Sin(100 * Mathf.Deg2Rad));
        int caught = 0;
        for (int i = 0; i < 100; i++)
            if (Fielding.Resolve(new Shot { Speed = speed, Elevation = 50 }, fielders, 0, new Random(i)).Result.Out == Dismissal.Caught) caught++;
        Assert.Greater(caught, 60);
    }

    [Test] public void HardGroundShotThroughEmptyFieldIsFour()
    {
        var f = Fielding.Resolve(new Shot { Speed = 34, Elevation = 3 }, new Vector3[0], 0, new Random(1));
        Assert.AreEqual(4, f.Result.Runs);
    }

    [Test] public void AiT20TotalsLookLikeCricket()
    {
        var rng = new Random(42); float runs = 0, wickets = 0; int n = 300;
        for (int i = 0; i < n; i++)
        {
            var m = new Match(Format.T20, 0);
            while (m.All.Count == 1) m.Apply(Ai.SimBall(m, 0.6f, 0.6f, rng));
            runs += m.All[0].Runs; wickets += m.All[0].Wickets;
        }
        TestContext.WriteLine($"avg {runs / n:0} for {wickets / n:0.0}");
        Assert.That(runs / n, Is.InRange(100, 230));
        Assert.That(wickets / n, Is.InRange(3, 10));
    }

    [TestCase(Format.ODI, 30, 50)] [TestCase(Format.Test, 55, 130)]
    public void LongerFormatsHaveLongerInnings(Format f, int minOvers, int maxOvers)
    {
        var rng = new Random(11); float balls = 0; int n = 80;
        for (int i = 0; i < n; i++)
        {
            var m = new Match(f, 0);
            while (m.All.Count == 1 && !m.Over) m.Apply(Ai.SimBall(m, 0.6f, 0.6f, rng));
            balls += m.All[0].Balls;
        }
        TestContext.WriteLine($"{f}: avg first innings {balls / n / 6:0} overs");
        Assert.That(balls / n / 6, Is.InRange(minOvers, maxOvers));
    }

    [Test] public void SimulatedMatchesAlwaysFinish()
    {
        var rng = new Random(7);
        foreach (Format f in Enum.GetValues(typeof(Format)))
            for (int i = 0; i < 10; i++)
            {
                var m = new Match(f, i % 2); int guard = 0;
                while (!m.Over && guard++ < 100000)
                    if (m.AwaitingFollowOnChoice) m.ChooseFollowOn(i % 2 == 0);
                    else m.Apply(Ai.SimBall(m, 0.6f, 0.6f, rng));
                Assert.IsTrue(m.Over, f.ToString());
            }
    }
}
