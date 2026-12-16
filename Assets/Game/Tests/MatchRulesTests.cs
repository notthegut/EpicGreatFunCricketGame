using Cricket.Core;
using NUnit.Framework;

public class MatchRulesTests
{
    static void Runs(Match m, int runs) => m.Apply(BallResult.Scored(runs));
    static void Out(Match m) => m.Apply(BallResult.Wicket(Dismissal.Bowled));
    static void AllOut(Match m) { for (int i = 0; i < 10; i++) Out(m); }
    static void Sixes(Match m, int n) { for (int i = 0; i < n; i++) Runs(m, 6); }

    [Test] public void SingleRotatesStrike()
    {
        var m = new Match(Format.T20, 0); Runs(m, 1);
        Assert.AreEqual(1, m.Current.Striker);
    }

    [Test] public void EndOfOverRotatesStrike()
    {
        var m = new Match(Format.T20, 0); for (int i = 0; i < 6; i++) Runs(m, 0);
        Assert.AreEqual(1, m.Current.Striker);
    }

    [Test] public void SingleOffLastBallKeepsStrike()
    {
        var m = new Match(Format.T20, 0); for (int i = 0; i < 5; i++) Runs(m, 0);
        Runs(m, 1);
        Assert.AreEqual(0, m.Current.Striker);
    }

    [Test] public void WideIsNotALegalBall()
    {
        var m = new Match(Format.T20, 0);
        m.Apply(new BallResult { Extra = Extra.Wide });
        Assert.AreEqual(1, m.Current.Runs);
        Assert.AreEqual(0, m.Current.Balls);
        Assert.AreEqual(0, m.Current.BatBalls[0]);
    }

    [Test] public void NoBallSixIsSeven()
    {
        var m = new Match(Format.T20, 0);
        m.Apply(new BallResult { Extra = Extra.NoBall, Runs = 6 });
        Assert.AreEqual(7, m.Current.Runs);
        Assert.AreEqual(6, m.Current.BatRuns[0]);
    }

    [Test] public void CannotBeBowledOffNoBall()
    {
        var m = new Match(Format.T20, 0);
        m.Apply(new BallResult { Extra = Extra.NoBall, Out = Dismissal.Bowled });
        Assert.AreEqual(0, m.Current.Wickets);
    }

    [Test] public void NewBatterComesIn()
    {
        var m = new Match(Format.T20, 0); Out(m);
        Assert.AreEqual(2, m.Current.Striker);
    }

    [TestCase(Format.T20, 20)] [TestCase(Format.ODI, 50)] [TestCase(Format.Quick, 5)]
    public void InningsEndsOnOvers(Format f, int overs)
    {
        var m = new Match(f, 0);
        for (int i = 0; i < overs * 6 - 1; i++) Runs(m, 0);
        Assert.AreEqual(1, m.All.Count);
        Runs(m, 0);
        Assert.AreEqual(2, m.All.Count);
        Assert.AreEqual(1, m.Current.Team);
    }

    [Test] public void ChaseEndsAsSoonAsTargetReached()
    {
        var m = new Match(Format.T20, 0); Runs(m, 4); AllOut(m);
        Assert.AreEqual(5, m.Target);
        Runs(m, 6);
        Assert.IsTrue(m.Over);
        Assert.AreEqual(1, m.Winner);
        Assert.AreEqual("won by 10 wickets", m.ResultText);
    }

    [Test] public void DefendingSideWinsByRuns()
    {
        var m = new Match(Format.T20, 0); Sixes(m, 2); AllOut(m); Runs(m, 4); AllOut(m);
        Assert.AreEqual(0, m.Winner);
        Assert.AreEqual("won by 8 runs", m.ResultText);
    }

    [Test] public void Tie()
    {
        var m = new Match(Format.T20, 0); Runs(m, 4); AllOut(m); Runs(m, 4); AllOut(m);
        Assert.IsTrue(m.Over);
        Assert.AreEqual(-1, m.Winner);
        Assert.AreEqual("Match tied", m.ResultText);
    }

    [Test] public void FollowOnOfferedAt200()
    {
        var m = new Match(Format.Test, 0); Sixes(m, 34); AllOut(m); Runs(m, 4); AllOut(m);
        Assert.IsTrue(m.AwaitingFollowOnChoice);
        m.ChooseFollowOn(true);
        Assert.AreEqual(1, m.Current.Team);
    }

    [Test] public void NoFollowOnBelow200()
    {
        var m = new Match(Format.Test, 0); Sixes(m, 33); AllOut(m); AllOut(m);
        Assert.IsFalse(m.AwaitingFollowOnChoice);
        Assert.AreEqual(0, m.Current.Team);
    }

    [Test] public void InningsVictoryAfterFollowOn()
    {
        var m = new Match(Format.Test, 0); Sixes(m, 50); m.Declare(); AllOut(m);
        m.ChooseFollowOn(true); Runs(m, 4); AllOut(m);
        Assert.IsTrue(m.Over);
        Assert.AreEqual(0, m.Winner);
        Assert.AreEqual("won by an innings and 296 runs", m.ResultText);
    }

    [Test] public void FourthInningsChaseAfterFollowOn()
    {
        var m = new Match(Format.Test, 0); Sixes(m, 40); m.Declare(); AllOut(m);
        m.ChooseFollowOn(true); Sixes(m, 42); AllOut(m);
        Assert.AreEqual(0, m.Current.Team);
        Assert.AreEqual(13, m.Target);
        Sixes(m, 3);
        Assert.AreEqual(0, m.Winner);
    }

    [Test] public void TestDrawsWhenTimeRunsOut()
    {
        var m = new Match(Format.Test, 0);
        for (int i = 0; i < Match.TestBalls; i++) Runs(m, 0);
        Assert.IsTrue(m.Over);
        Assert.AreEqual("Match drawn", m.ResultText);
    }

    [Test] public void CannotDeclareInLimitedOvers()
    {
        var m = new Match(Format.ODI, 0);
        Assert.IsFalse(m.CanDeclare);
    }

    [Test] public void TargetIsNullBeforeTheChase()
    {
        Assert.IsNull(new Match(Format.T20, 0).Target);
    }
}
