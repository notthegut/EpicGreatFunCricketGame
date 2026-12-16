using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Cricket.Core
{
    // Coordinates: batter's stumps at z=0, bowler at +z, off side (right-hander) is +x.
    public enum BallType { Pace, Inswing, Outswing, Yorker, Bouncer, Slower, OffBreak, LegBreak, Googly }

    public class Delivery
    {
        public const float ReleaseZ = 18.9f, ReleaseY = 2.1f, ReleaseX = 0.45f, ContactZ = 1.25f;
        public readonly BallType Type;
        public readonly float LineX, LengthZ, Speed, Swing, Turn, Bounce;
        public readonly float BounceTime;
        readonly float vz, vy, vz2, vx2, vy2;

        public Delivery(BallType type, float lineX, float lengthZ, float pace = 1f)
        {
            Type = type; LineX = lineX;
            float speed = 30, swing = 0, turn = 0, bounce = 0.55f;
            switch (type)
            {
                case BallType.Inswing: speed = 28; swing = 0.55f; break;
                case BallType.Outswing: speed = 28; swing = -0.55f; break;
                case BallType.Yorker: speed = 31; bounce = 0.3f; break;
                case BallType.Bouncer: speed = 31; bounce = 0.78f; break;
                case BallType.Slower: speed = 21; bounce = 0.5f; break;
                case BallType.OffBreak: speed = 18; turn = -1.5f; swing = 0.2f; bounce = 0.6f; break;
                case BallType.LegBreak: speed = 17; turn = 1.8f; swing = -0.25f; bounce = 0.62f; break;
                case BallType.Googly: speed = 17.5f; turn = -1.6f; swing = -0.2f; bounce = 0.62f; break;
            }
            Speed = speed * pace; Swing = swing; Turn = turn; Bounce = bounce;
            LengthZ = Mathf.Clamp(lengthZ, 0.6f, 13f);
            vz = Speed;
            BounceTime = (ReleaseZ - LengthZ) / vz;
            vy = (4.905f * BounceTime * BounceTime - ReleaseY) / BounceTime;
            vz2 = vz * 0.88f;
            vx2 = (LineX - ReleaseX) / BounceTime + Turn;
            vy2 = Mathf.Abs(vy - 9.81f * BounceTime) * Bounce;
        }

        public Vector3 At(float t)
        {
            if (t <= BounceTime)
            {
                float u = t / BounceTime;
                // Swing bows the path but the ball still pitches on the chosen spot.
                float x = Mathf.Lerp(ReleaseX, LineX, u) - Swing * Mathf.Sin(Mathf.PI * u);
                return new Vector3(x, ReleaseY + vy * t - 4.905f * t * t, ReleaseZ - vz * t);
            }
            float s = t - BounceTime;
            float y = vy2 * s - 4.905f * s * s;
            float second = vy2 / 4.905f;
            if (s > second) { float r = s - second; y = Mathf.Max(0, vy2 * 0.4f * r - 4.905f * r * r); }
            return new Vector3(LineX + vx2 * s, y, LengthZ - vz2 * s);
        }

        public float TimeAtZ(float z) =>
            z >= LengthZ ? (ReleaseZ - z) / vz : BounceTime + (LengthZ - z) / vz2;
    }

    public enum ContactKind { Miss, Edge, Good, Perfect }

    public struct Swing
    {
        public bool Played;
        public float TimingError;   // seconds, negative = early
        public float BatterX;       // where the batter's feet are
        public float Foot;          // -1 back foot .. +1 front foot
        public float Aim;           // -1 leg .. +1 off
        public bool Loft;
    }

    public struct Shot
    {
        public ContactKind Kind;
        public float AngleDeg;      // 0 = straight back at the bowler, + = off side, 180 = behind
        public float Speed, Elevation;
    }

    public static class Batting
    {
        public const float BatOffset = 0.35f, CleanReach = 0.30f, EdgeReach = 0.50f;
        public const float PerfectWindow = 0.045f, GoodWindow = 0.12f, EdgeWindow = 0.19f;

        public static Shot Contact(Delivery d, Swing s, Random rng)
        {
            var shot = new Shot { Kind = ContactKind.Miss };
            if (!s.Played) return shot;
            var p = d.At(d.TimeAtZ(Delivery.ContactZ));
            float lateral = Mathf.Abs(p.x - (s.BatterX + BatOffset));
            float t = Mathf.Abs(s.TimingError);
            if (t > EdgeWindow || lateral > EdgeReach || p.y > 2.0f) return shot;

            float wantFoot = d.LengthZ < 5.5f ? 1 : d.LengthZ > 8f ? -1 : 0;
            float footPenalty = wantFoot == 0 ? 0 : Mathf.Clamp01(-wantFoot * s.Foot);
            float q = 1f - 0.55f * (t / EdgeWindow) - 0.3f * (lateral / EdgeReach) - 0.25f * footPenalty;

            if (t > GoodWindow || lateral > CleanReach || q < 0.3f)
            {
                shot.Kind = ContactKind.Edge;
                shot.AngleDeg = (p.x > s.BatterX + BatOffset ? 1 : -1) * (120 + (float)rng.NextDouble() * 50);
                shot.Speed = 10 + (float)rng.NextDouble() * 10;
                shot.Elevation = 5 + (float)rng.NextDouble() * 30;
                return shot;
            }
            shot.Kind = t <= PerfectWindow && q > 0.75f ? ContactKind.Perfect : ContactKind.Good;
            // Early swings drag to leg, late swings slice to off.
            shot.AngleDeg = Mathf.Clamp(s.Aim * 110f + s.TimingError / GoodWindow * 35f, -150, 150);
            shot.Speed = Mathf.Lerp(14, 34, q) + (shot.Kind == ContactKind.Perfect ? 4 : 0);
            shot.Elevation = s.Loft ? Mathf.Lerp(48, 34, q) : 3;
            return shot;
        }

        /// Dismissal or extra when the bat did not touch the ball.
        public static BallResult NoContact(Delivery d, float batterX)
        {
            var at = d.At(d.TimeAtZ(0));
            bool hitting = Mathf.Abs(at.x) < 0.15f && at.y < 0.75f;
            if (hitting)
            {
                var pad = d.At(d.TimeAtZ(Delivery.ContactZ));
                bool onPad = Mathf.Abs(pad.x - batterX) < 0.14f && pad.y < 0.7f && d.LineX > -0.15f;
                return BallResult.Wicket(onPad ? Dismissal.LBW : Dismissal.Bowled);
            }
            if (Mathf.Abs(at.x) > 1.05f || at.y > 2.0f) return new BallResult { Extra = Extra.Wide };
            return BallResult.Scored(0);
        }
    }

    public class FieldPlay
    {
        public BallResult Result;
        public Vector3 End;
        public int Fielder = -1;
        public float Duration;
        public bool Aerial, HotZone;
    }

    public static class Fielding
    {
        public const float Rope = 64f, HotZoneCut = 9f, HotZoneHalfWidth = 13f;
        public static readonly Vector3 Middle = new Vector3(0, 0, 10);

        static readonly Vector2[][] Fields =   // (angle deg, distance from middle)
        {
            new[]{ V(180,11), V(160,14), V(105,27), V(62,28), V(28,55), V(-28,55), V(-65,28), V(-105,52), V(-140,30) },
            new[]{ V(180,11), V(130,50), V(85,55), V(45,26), V(15,57), V(-20,27), V(-55,57), V(-95,27), V(-145,52) },
            new[]{ V(180,11), V(150,15), V(115,28), V(75,50), V(35,28), V(-12,57), V(-48,28), V(-88,56), V(-125,28) },
            new[]{ V(180,11), V(140,28), V(95,56), V(55,56), V(10,28), V(-35,28), V(-72,57), V(-112,28), V(-155,54) },
        };
        static Vector2 V(float a, float r) => new Vector2(a, r);

        public static Vector3 At(float angleDeg, float dist)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return Middle + new Vector3(Mathf.Sin(a) * dist, 0, Mathf.Cos(a) * dist);
        }

        public static Vector3[] Placement(int over)
        {
            var f = Fields[over % Fields.Length];
            var r = new Vector3[f.Length];
            for (int i = 0; i < f.Length; i++) r[i] = At(f[i].x, f[i].y);
            return r;
        }

        public static float[] HotZones(int over)
        {
            var rng = new Random(over * 7919 + 17);
            return new[] { rng.Next(15, 85), -rng.Next(15, 85), rng.Next(95, 150) * (rng.Next(2) * 2 - 1f) };
        }

        public static float RopeAt(float angleDeg, int over)
        {
            foreach (var z in HotZones(over))
                if (Mathf.Abs(Mathf.DeltaAngle(angleDeg, z)) < HotZoneHalfWidth) return Rope - HotZoneCut;
            return Rope;
        }

        public static FieldPlay Resolve(Shot s, IList<Vector3> fielders, int over, Random rng)
        {
            var fp = new FieldPlay { Aerial = s.Elevation > 12 };
            float rope = RopeAt(s.AngleDeg, over);
            fp.HotZone = rope < Rope;
            float e = s.Elevation * Mathf.Deg2Rad;
            if (fp.Aerial)
            {
                float range = s.Speed * s.Speed * Mathf.Sin(2 * e) / 9.81f * 0.82f;
                float hang = 2 * s.Speed * Mathf.Sin(e) / 9.81f;
                var land = At(s.AngleDeg, range);
                fp.End = land; fp.Duration = hang;
                if (range >= rope) { fp.Result = BallResult.Scored(6); return fp; }
                int best = Nearest(fielders, land, out float dist);
                fp.Fielder = best;
                float reach = 1.5f + 5.5f * Mathf.Max(0, hang - 0.5f);
                if (dist < reach && rng.NextDouble() < 0.82) { fp.Result = BallResult.Wicket(Dismissal.Caught); return fp; }
                fp.Result = BallResult.Scored(RunsFor(range));
                return fp;
            }

            float roll = s.Speed * s.Speed / 11f;
            float stopAt = Mathf.Min(roll, rope);
            for (float d = 4; d <= stopAt; d += 1.5f)
            {
                var p = At(s.AngleDeg, d);
                float t = d / (s.Speed * 0.8f);
                int f = Nearest(fielders, p, out float dist);
                if (dist < 1.2f + 6f * t)
                {
                    fp.End = p; fp.Fielder = f; fp.Duration = t;
                    fp.Result = BallResult.Scored(RunsFor(d));
                    return fp;
                }
            }
            fp.End = At(s.AngleDeg, stopAt); fp.Duration = stopAt / (s.Speed * 0.75f);
            if (roll >= rope) { fp.Result = BallResult.Scored(4); return fp; }
            fp.Fielder = Nearest(fielders, fp.End, out _);
            fp.Result = BallResult.Scored(RunsFor(stopAt));
            return fp;
        }

        static int RunsFor(float dist) => dist < 16 ? 0 : dist < 38 ? 1 : dist < 54 ? 2 : 3;

        static int Nearest(IList<Vector3> fs, Vector3 p, out float dist)
        {
            int best = -1; dist = float.MaxValue;
            for (int i = 0; i < fs.Count; i++)
            {
                float d = Vector3.Distance(fs[i], p);
                if (d < dist) { dist = d; best = i; }
            }
            return best;
        }
    }

    public static class Ai
    {
        static readonly BallType[] Pace = { BallType.Pace, BallType.Inswing, BallType.Outswing, BallType.Yorker, BallType.Bouncer, BallType.Slower };
        static readonly BallType[] Spin = { BallType.OffBreak, BallType.LegBreak, BallType.Googly };

        public static BallType[] TypesFor(bool spinner) => spinner ? Spin : Pace;

        public static Delivery Bowl(bool spinner, float skill, Random rng, float pace)
        {
            var types = TypesFor(spinner);
            var t = types[rng.Next(types.Length)];
            float len = t == BallType.Yorker ? 1.7f : t == BallType.Bouncer ? 10.3f : 3.5f + (float)rng.NextDouble() * 5f;
            float spread = Mathf.Lerp(0.75f, 0.28f, skill);
            float wantAtStumps = ((float)rng.NextDouble() * 2 - 1) * spread;
            // Pick the pitching line so that, after any turn, the ball arrives near wantAtStumps.
            var probe = new Delivery(t, 0, len, pace);
            float x0 = probe.At(probe.TimeAtZ(0)).x;
            var probe1 = new Delivery(t, 1, len, pace);
            float slope = probe1.At(probe1.TimeAtZ(0)).x - x0;
            return new Delivery(t, (wantAtStumps - x0) / slope, len, pace);
        }

        public static Swing Bat(Delivery d, float skill, float aggression, Random rng)
        {
            var at = d.At(d.TimeAtZ(Delivery.ContactZ));
            var end = d.At(d.TimeAtZ(0));
            if (Mathf.Abs(end.x) > 0.75f && rng.NextDouble() < 0.5 + 0.4 * skill)
                return new Swing { BatterX = -0.45f };
            bool tricky = d.Type == BallType.Yorker || d.Type == BallType.Googly || d.Type == BallType.Slower;
            float sigma = Mathf.Lerp(0.16f, 0.07f, skill) * (tricky ? 1.35f : 1f);
            return new Swing
            {
                Played = true,
                TimingError = Gauss(rng) * sigma,
                BatterX = at.x - Batting.BatOffset + Gauss(rng) * Mathf.Lerp(0.28f, 0.12f, skill),
                Foot = d.LengthZ < 6.5f ? 1 : -1,
                Aim = (float)rng.NextDouble() * 2 - 1,
                Loft = rng.NextDouble() < aggression,
            };
        }

        static float Gauss(Random r) =>
            (float)(Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()));

        /// One whole ball resolved without graphics, for simulating overs.
        public static BallResult SimBall(Match m, float batSkill, float bowlSkill, Random rng)
        {
            var d = Bowl(rng.Next(3) == 0, bowlSkill, rng, 1f);
            float aggr = m.IsTest ? 0.06f : m.Format == Format.ODI ? 0.17f : 0.3f;
            var sw = Bat(d, batSkill, aggr, rng);
            var shot = Batting.Contact(d, sw, rng);
            int over = m.Current.Balls / 6;
            var r = shot.Kind == ContactKind.Miss ? Batting.NoContact(d, sw.BatterX)
                : Fielding.Resolve(shot, Fielding.Placement(over), over, rng).Result;
            // Batters protect their wicket more the longer the format.
            float survive = m.IsTest ? 0.72f : m.Format == Format.ODI ? 0.55f : 0f;
            if (r.Out != Dismissal.None && rng.NextDouble() < survive) r = BallResult.Scored(0);
            return r;
        }
    }
}
