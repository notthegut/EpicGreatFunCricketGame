using System;
using System.Collections.Generic;

namespace Cricket.Core
{
    public enum Format { Quick, T20, ODI, Test }
    public enum Dismissal { None, Bowled, Caught, LBW, RunOut }
    public enum Extra { None, Wide, NoBall }

    public struct BallResult
    {
        public int Runs;            // off the bat / run between wickets
        public Extra Extra;         // wide and no-ball each add one penalty run
        public Dismissal Out;

        public static BallResult Scored(int runs) => new BallResult { Runs = runs };
        public static BallResult Wicket(Dismissal d) => new BallResult { Out = d };
        public bool Legal => Extra == Extra.None;
    }

    [Serializable]
    public class Innings
    {
        public int Team, Runs, Wickets, Balls, Extras;
        public int Striker = 0, NonStriker = 1, NextIn = 2;
        public int[] BatRuns = new int[11], BatBalls = new int[11];
        public bool Closed, Declared;
        public List<string> ThisOver = new List<string>();
        public string Overs => $"{Balls / 6}.{Balls % 6}";
    }

    public class Match
    {
        public const int FollowOnLead = 200;
        public const int TestBalls = 5 * 90 * 6;

        public readonly Format Format;
        public readonly int OversPerInnings;   // 0 = unlimited (Test)
        public readonly int FirstBatting;
        public readonly List<Innings> All = new List<Innings>();
        public int BallsInMatch;
        public bool Over { get; private set; }
        public int Winner { get; private set; } = -1;   // -1 = tie or draw
        public string ResultText { get; private set; } = "";
        public bool AwaitingFollowOnChoice { get; private set; }

        public Innings Current => All[All.Count - 1];
        public bool IsTest => Format == Format.Test;
        public int Day => Math.Min(5, BallsInMatch / (90 * 6) + 1);

        public Match(Format format, int firstBatting, int quickOvers = 5)
        {
            Format = format;
            FirstBatting = firstBatting;
            OversPerInnings = format == Format.T20 ? 20 : format == Format.ODI ? 50 : format == Format.Test ? 0 : quickOvers;
            All.Add(new Innings { Team = firstBatting });
        }

        public int TotalFor(int team)
        {
            int t = 0;
            foreach (var i in All) if (i.Team == team) t += i.Runs;
            return t;
        }

        bool IsFinalInnings => All.Count == (IsTest ? 4 : 2);

        /// Runs the batting side needs to win, or null when this is not a chase.
        public int? Target
        {
            get
            {
                if (!IsFinalInnings) return null;
                int bat = Current.Team;
                return TotalFor(1 - bat) - (TotalFor(bat) - Current.Runs) + 1;
            }
        }

        public void Apply(BallResult b)
        {
            if (Over || AwaitingFollowOnChoice || Current.Closed)
                throw new InvalidOperationException("No ball can be bowled now");
            var inn = Current;

            // Only a run out can happen off a wide or a no-ball in this game.
            if (!b.Legal && b.Out != Dismissal.RunOut) b.Out = Dismissal.None;
            if (b.Extra == Extra.Wide) { inn.Extras += 1 + b.Runs; }
            else
            {
                if (b.Extra == Extra.NoBall) inn.Extras += 1;
                inn.BatRuns[inn.Striker] += b.Runs;
                inn.BatBalls[inn.Striker]++;
            }
            inn.Runs += b.Runs + (b.Legal ? 0 : 1);

            inn.ThisOver.Add(b.Out != Dismissal.None ? "W"
                : b.Extra == Extra.Wide ? "wd" : b.Extra == Extra.NoBall ? "nb" + (b.Runs > 0 ? "+" + b.Runs : "")
                : b.Runs == 0 ? "•" : b.Runs.ToString());

            if (b.Runs % 2 == 1 && b.Runs != 4 && b.Runs != 6) Swap(inn);

            if (b.Out != Dismissal.None)
            {
                inn.Wickets++;
                if (inn.Wickets < 10) inn.Striker = inn.NextIn++;
            }

            if (b.Legal)
            {
                inn.Balls++;
                BallsInMatch++;
                if (inn.Balls % 6 == 0) Swap(inn);
            }

            var target = Target;
            if (target.HasValue && inn.Runs >= target.Value) { inn.Closed = true; Finish(); return; }
            if (inn.Wickets >= 10 || (OversPerInnings > 0 && inn.Balls >= OversPerInnings * 6)) { EndInnings(); return; }
            if (IsTest && BallsInMatch >= TestBalls) { inn.Closed = true; Draw(); }
        }

        /// Call when the UI starts showing a new over.
        public void ClearOverLog() => Current.ThisOver.Clear();

        static void Swap(Innings i) { (i.Striker, i.NonStriker) = (i.NonStriker, i.Striker); }

        public bool CanDeclare => IsTest && !Over && !AwaitingFollowOnChoice && All.Count < 4;

        public void Declare()
        {
            if (!CanDeclare) throw new InvalidOperationException("Cannot declare now");
            Current.Declared = true;
            EndInnings();
        }

        void EndInnings()
        {
            Current.Closed = true;
            int n = All.Count;
            if (!IsTest)
            {
                if (n == 1) All.Add(new Innings { Team = 1 - FirstBatting });
                else Finish();
                return;
            }
            int second = 1 - FirstBatting;
            switch (n)
            {
                case 1: All.Add(new Innings { Team = second }); break;
                case 2:
                    if (TotalFor(FirstBatting) - TotalFor(second) >= FollowOnLead) AwaitingFollowOnChoice = true;
                    else All.Add(new Innings { Team = FirstBatting });
                    break;
                case 3:
                    int next = 1 - Current.Team;
                    // The side due to bat last is already ahead: an innings victory.
                    if (TotalFor(next) > TotalFor(1 - next)) Finish();
                    else All.Add(new Innings { Team = next });
                    break;
                default: Finish(); break;
            }
        }

        public void ChooseFollowOn(bool enforce)
        {
            if (!AwaitingFollowOnChoice) throw new InvalidOperationException("No follow-on to decide");
            AwaitingFollowOnChoice = false;
            All.Add(new Innings { Team = enforce ? 1 - FirstBatting : FirstBatting });
        }

        public void Draw()
        {
            Over = true; Winner = -1; ResultText = "Match drawn";
            AwaitingFollowOnChoice = false;
        }

        void Finish()
        {
            Over = true;
            int a = TotalFor(0), b = TotalFor(1);
            if (a == b) { Winner = -1; ResultText = "Match tied"; return; }
            Winner = a > b ? 0 : 1;
            int margin = Math.Abs(a - b);
            if (Current.Team == Winner && IsFinalInnings)
            {
                int w = 10 - Current.Wickets;
                ResultText = $"won by {w} wicket{(w == 1 ? "" : "s")}";
            }
            else if (IsTest && All.Count == 3)
                ResultText = $"won by an innings and {margin} run{(margin == 1 ? "" : "s")}";
            else ResultText = $"won by {margin} run{(margin == 1 ? "" : "s")}";
        }
    }
}
