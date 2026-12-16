using System.Collections;
using Cricket.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using Random = System.Random;

namespace Cricket
{
    public class Game : MonoBehaviour
    {
        const int User = 0;
        static readonly Vector2 Mid = new Vector2(0.5f, 0.5f), Top = new Vector2(0.5f, 1), Bottom = new Vector2(0.5f, 0),
            TL = new Vector2(0, 1), TR = new Vector2(1, 1), BR = new Vector2(1, 0), BL = new Vector2(0, 0);

        World world;
        UI ui;
        AudioSource audioSrc;
        AudioClip crack, cheer;
        readonly Random rng = new Random();

        public Match match;
        Team[] teams = new Team[2];
        Format format;
        int myTeam = 2, oppTeam = 1, quickOvers = 5, difficulty = 1;
        bool career;
        Coroutine loop;
        int simBalls;           // balls left to resolve without graphics
        int hotZoneBoundaries;

        Text score, detail, overLog, message, hint;
        float SkillAi => new[] { 0.35f, 0.6f, 0.85f }[difficulty];
        float PaceScale => new[] { 0.72f, 0.85f, 1f }[difficulty];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("Game").AddComponent<Game>();

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            EnhancedTouchSupport.Enable();
            world = new World();
            ui = new UI();
#if UNITY_EDITOR || DEBUG
            Monetisation.Ads = new TestAds(ui);
            Monetisation.Store = new TestStore(ui);
#endif
            audioSrc = gameObject.AddComponent<AudioSource>();
            crack = Noise("crack", 0.12f, t => Mathf.Exp(-t * 55));
            cheer = Noise("cheer", 1.8f, t => Mathf.Sin(Mathf.PI * t / 1.8f) * 0.22f);
            Home();
        }

        static AudioClip Noise(string name, float seconds, System.Func<float, float> envelope)
        {
            int n = (int)(44100 * seconds);
            var data = new float[n];
            var r = new Random(5);
            float prev = 0;
            for (int i = 0; i < n; i++)
            {
                prev = Mathf.Lerp(prev, (float)r.NextDouble() * 2 - 1, 0.35f);
                data[i] = prev * envelope(i / 44100f);
            }
            var clip = AudioClip.Create(name, n, 1, 44100, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------------ menus

        void Backdrop()
        {
            teams[0] = Team.All[myTeam]; teams[1] = Team.All[oppTeam];
            world.Dress(0, 1, teams, User);
            world.SetOver(0);
            world.Umpire.Root.gameObject.SetActive(true);
            world.Marker.gameObject.SetActive(false);
            SetStance(-0.45f, 0);
            World.Place(world.Partner, new Vector3(1.1f, 0, 18.4f));
            World.Place(world.Bowler, new Vector3(0.7f, 0, 26));
            World.Place(world.Umpire, new Vector3(-0.3f, 0, 21.8f));
            world.Ball.position = new Vector3(0.45f, 1, 26);
        }

        void View(Vector3 pos, Vector3 look, float fov)
        {
            world.Cam.transform.position = pos;
            world.Cam.transform.LookAt(look);
            world.Cam.fieldOfView = fov;
        }

        void Header(string title, System.Action back)
        {
            ui.Label(title, 64, Top, new Vector2(0, -30), new Vector2(1100, 90), UI.Accent);
            ui.Btn("Back", TL, new Vector2(30, -30), new Vector2(210, 90), back);
            ui.Label(Profile.Data.Coins + " coins", 40, TR, new Vector2(-40, -30), new Vector2(380, 90), UI.Accent);
        }

        public void Home()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null; match = null; career = false;
            Backdrop();
            View(new Vector3(-9, 5, -12), new Vector3(2, 1, 12), 50);
            ui.NewScreen("Home");
            ui.Box(TL, new Vector2(40, -40), new Vector2(720, 1000), UI.Panel);
            ui.Label("EPIC GREAT FUN", 58, TL, new Vector2(60, -75), new Vector2(680, 75));
            ui.Label("CRICKET", 110, TL, new Vector2(60, -140), new Vector2(680, 130), UI.Accent);
            float y = -310;
            void Item(string label, System.Action a, Color? c = null)
            {
                ui.Btn(label, TL, new Vector2(100, y), new Vector2(600, 88), a, c); y -= 102;
            }
            Item("Quick match", () => Setup(Format.Quick), UI.Accent);
            Item("T20", () => Setup(Format.T20));
            Item("One day (50 overs)", () => Setup(Format.ODI));
            Item("Test match", () => Setup(Format.Test));
            Item("Career", CareerScreen);
            Item("Online", () => ui.Dialog("Online", "Online matches are the next milestone.", ("OK", null)));
            ui.Btn("Locker", TL, new Vector2(100, y), new Vector2(290, 88), () => Locker(Slot.Skin));
            ui.Btn("Shop", TL, new Vector2(410, y), new Vector2(290, 88), Shop);
            ui.Label(Profile.Data.Coins + " coins", 42, TR, new Vector2(-40, -40), new Vector2(380, 80), UI.Accent);
        }

        void CareerScreen()
        {
            var c = Profile.Data.Career;
            ui.NewScreen("Career");
            Header("Career", Home);
            ui.Box(Mid, Vector2.zero, new Vector2(1100, 650), UI.Panel);
            for (int i = 0; i < Career.Tiers.Length; i++)
                ui.Btn($"{Career.Tiers[i]}\n{(i < c.Tier ? "Done" : i == c.Tier ? "Current" : "Locked")}", Mid,
                    new Vector2((i - 1.5f) * 260, 190), new Vector2(240, 160), () => { }, i == c.Tier ? UI.Accent : (Color?)null, null, 28);
            ui.Label($"Season {c.Season}   Played {c.Played}/{Career.SeasonLength}   Won {c.Won}/{Career.WinsToPromote}   Titles {c.Titles}", 36, Mid, new Vector2(0, 10), new Vector2(1040, 70));
            ui.Label($"Win {Career.WinsToPromote} of {Career.SeasonLength} matches to move up", 32, Mid, new Vector2(0, -55), new Vector2(1000, 60));
            ui.Btn("Play next match", Mid, new Vector2(0, -210), new Vector2(520, 110), () => { Setup(c.NextFormat); career = true; }, UI.Accent);
        }

        void Setup(Format f)
        {
            format = f;
            ui.NewScreen("Setup");
            Header(f == Format.Quick ? "Quick match" : f.ToString(), Home);
            ui.Box(Mid, new Vector2(0, -40), new Vector2(1300, 800), UI.Panel);
            void Cycle(float y, string label, System.Func<string> value, System.Action<int> step)
            {
                ui.Label(label, 34, Mid, new Vector2(-450, y), new Vector2(300, 80));
                Text t = ui.Label(value(), 42, Mid, new Vector2(110, y), new Vector2(520, 80), UI.Accent);
                ui.Btn("<", Mid, new Vector2(-220, y), new Vector2(100, 90), () => { step(-1); t.text = value(); });
                ui.Btn(">", Mid, new Vector2(440, y), new Vector2(100, 90), () => { step(1); t.text = value(); });
            }
            int Wrap(int v, int n) => (v + n) % n;
            Cycle(250, "Your team", () => Team.All[myTeam].Name, d =>
            {
                do myTeam = Wrap(myTeam + d, Team.All.Length); while (myTeam == oppTeam);
                Backdrop();
            });
            Cycle(130, "Opponent", () => Team.All[oppTeam].Name, d =>
            {
                do oppTeam = Wrap(oppTeam + d, Team.All.Length); while (myTeam == oppTeam);
                Backdrop();
            });
            string[] levels = { "Easy", "Medium", "Hard" };
            Cycle(10, "Difficulty", () => levels[difficulty], d => difficulty = Wrap(difficulty + d, 3));
            int[] overs = { 2, 5, 10 };
            if (f == Format.Quick)
                Cycle(-110, "Overs", () => quickOvers.ToString(), d => quickOvers = overs[Wrap(System.Array.IndexOf(overs, quickOvers) + d, 3)]);
            ui.Btn("Bat first", Mid, new Vector2(-280, -310), new Vector2(500, 120), () => StartMatch(User), UI.Accent);
            ui.Btn("Bowl first", Mid, new Vector2(280, -310), new Vector2(500, 120), () => StartMatch(1 - User), UI.Accent);
        }

        void Locker(Slot slot)
        {
            Backdrop();
            bool scenery = slot == Slot.Pitch || slot == Slot.Stadium;
            if (scenery) View(new Vector3(-16, 13, -22), new Vector3(6, 0, 14), 55);
            else View(new Vector3(0.9f, 1.35f, -2.5f), new Vector3(0.9f, 0.95f, 1.2f), 42);
            world.Fielders[0].Root.gameObject.SetActive(scenery);
            if (slot == Slot.Ball) { world.Ball.position = new Vector3(0.35f, 1.35f, -0.9f); world.ResetTrail(); }
            ui.NewScreen("Locker");
            Header("Locker", Home);
            var slots = (Slot[])System.Enum.GetValues(typeof(Slot));
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                ui.Btn(s.ToString(), TL, new Vector2(30, -150 - i * 100), new Vector2(230, 88), () => Locker(s), s == slot ? UI.Accent : (Color?)null, null, 30);
            }
            int row = 0;
            foreach (var item in Catalog.In(slot))
            {
                var it = item;
                string state = Profile.Equipped(slot) == it ? "Equipped" : Profile.Owns(it) ? "Owned" : it.Price + " coins";
                var b = ui.Btn(it.Name + "\n" + state, TR, new Vector2(-30, -150 - row++ * 128), new Vector2(390, 114), () =>
                {
                    if (Profile.BuyOrEquip(it)) Locker(slot);
                    else ui.Dialog("Not enough coins", "Win matches to earn coins, or get some in the shop.", ("Shop", Shop), ("Close", null));
                }, Profile.Equipped(slot) == it ? UI.Accent : (Color?)null, null, 30);
                if (it.A.a > 0 && it.Name != "Team kit" && it.Name != "Team")
                    ui.Box(new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(34, 84), it.A, b.transform);
            }
        }

        void Shop()
        {
            ui.NewScreen("Shop");
            Header("Shop", Home);
            ui.Box(Mid, new Vector2(0, -40), new Vector2(1000, 720), UI.Panel);
            var store = Monetisation.Store;
            void Row(float y, string label, string id, bool owned)
            {
                string price = owned ? "Owned" : store == null ? "Unavailable" : store.Price(id);
                ui.Btn($"{label}   {price}", Mid, new Vector2(0, y), new Vector2(860, 130), () =>
                {
                    if (owned || store == null) return;
                    store.Buy(id, ok => { if (ok) { Products.Grant(id); Shop(); } });
                }, id == Products.RemoveAds ? UI.Accent : (Color?)null);
            }
            Row(160, "Remove ads", Products.RemoveAds, Profile.Data.NoAds);
            Row(0, "2,500 coins", Products.CoinsSmall, false);
            Row(-160, "15,000 coins", Products.CoinsLarge, false);
            ui.Btn("Skins, bats, helmets and more", Mid, new Vector2(0, -320), new Vector2(860, 110), () => Locker(Slot.Outfit));
        }

        // ------------------------------------------------------------------ match

        public void StartMatch(int firstBatting)
        {
            teams[0] = Team.All[myTeam]; teams[1] = Team.All[oppTeam];
            match = new Match(format, firstBatting, quickOvers);
            simBalls = 0; hotZoneBoundaries = 0;
            loop = StartCoroutine(Play());
        }

        void Hud(bool batting)
        {
            ui.NewScreen("Match");
            ui.Box(TL, new Vector2(25, -25), new Vector2(610, 190), UI.Panel);
            score = ui.Label("", 58, TL, new Vector2(40, -35), new Vector2(580, 72), UI.Accent);
            detail = ui.Label("", 29, TL, new Vector2(40, -105), new Vector2(580, 48));
            overLog = ui.Label("", 32, TL, new Vector2(40, -153), new Vector2(580, 50));
            message = ui.Label("", 76, Top, new Vector2(0, -225), new Vector2(1300, 130), UI.Accent);
            hint = ui.Label("", 27, Bottom, new Vector2(0, 12), new Vector2(1100, 70), new Color(1, 1, 1, 0.8f));
            ui.Btn("Quit", TR, new Vector2(-25, -25), new Vector2(230, 80), () =>
                ui.Dialog("Quit match?", "This match will not be saved.", ("Keep playing", null), ("Quit", Home)), null, null, 30);
            ui.Btn("Sim over", TR, new Vector2(-25, -120), new Vector2(230, 80), () => simBalls = 6 - match.Current.Balls % 6, null, null, 30);
            ui.Btn("Sim innings", TR, new Vector2(-25, -215), new Vector2(230, 80), () => simBalls = int.MaxValue, null, null, 30);
            if (batting && match.CanDeclare)
                ui.Btn("Declare", TR, new Vector2(-25, -310), new Vector2(230, 80), () =>
                    ui.Dialog("Declare?", "Your innings will end now.", ("Cancel", null), ("Declare", () => declareRequested = true)), null, null, 30);
            Refresh();
        }

        bool declareRequested;

        void Refresh()
        {
            var i = match.Current;
            score.text = $"{teams[i.Team].Name}  {i.Runs}/{i.Wickets}";
            string line = match.IsTest ? $"Overs {i.Overs}   Day {match.Day}   Innings {match.All.Count}"
                : $"Overs {i.Overs} / {match.OversPerInnings}";
            if (match.Target is int t) line += $"   Need {Mathf.Max(0, t - i.Runs)}";
            if (i.Wickets < 10) line += $"   Bat {i.BatRuns[i.Striker]} ({i.BatBalls[i.Striker]})";
            detail.text = line;
            int from = Mathf.Max(0, i.ThisOver.Count - 10);
            overLog.text = string.Join("  ", i.ThisOver.GetRange(from, i.ThisOver.Count - from));
        }

        IEnumerator Play()
        {
            while (!match.Over)
            {
                if (match.AwaitingFollowOnChoice)
                {
                    bool? choice = null;
                    if (match.FirstBatting == User)
                        ui.Dialog("Follow-on", "You lead by 200 or more. Make them bat again?", ("Enforce", () => choice = true), ("Bat again", () => choice = false));
                    else
                        ui.Dialog("Follow-on", "They lead by 200 or more and have asked you to follow on.", ("OK", () => choice = true));
                    yield return new WaitUntil(() => choice.HasValue);
                    match.ChooseFollowOn(choice.Value);
                    continue;
                }

                var inn = match.Current;
                bool batting = inn.Team == User;
                simBalls = 0; declareRequested = false;
                world.Dress(inn.Team, 1 - inn.Team, teams, User);
                Hud(batting);

                while (!match.Over && !match.AwaitingFollowOnChoice && match.Current == inn)
                {
                    if (inn.Balls % 6 == 0 && inn.ThisOver.FindAll(s => !s.StartsWith("wd") && !s.StartsWith("nb")).Count >= 6)
                        match.ClearOverLog();
                    if (declareRequested) { match.Declare(); break; }
                    if (simBalls > 0)
                    {
                        int chunk = 0;
                        while (simBalls > 0 && chunk++ < 120 && !match.Over && !match.AwaitingFollowOnChoice && match.Current == inn)
                        {
                            if (inn.Balls % 6 == 0 && inn.ThisOver.FindAll(s => !s.StartsWith("wd") && !s.StartsWith("nb")).Count >= 6)
                                match.ClearOverLog();
                            var r = Ai.SimBall(match, batting ? 0.6f : SkillAi, batting ? SkillAi : 0.6f, rng);
                            match.Apply(r);
                            if (r.Legal) simBalls--;
                        }
                        Refresh();
                        yield return null;
                        continue;
                    }
                    int over = inn.Balls / 6;
                    world.SetOver(over);
                    if (batting) yield return BatBall(over);
                    else yield return BowlBall(over);
                }

                if (!match.Over && match.Current != inn)
                {
                    bool go = false;
                    ui.Dialog(inn.Declared ? "Declared" : "Innings over",
                        $"{teams[inn.Team].Name} {inn.Runs}/{inn.Wickets} ({inn.Overs} overs)", ("Continue", () => go = true));
                    yield return new WaitUntil(() => go);
                }
            }
            Result();
        }

        void Result()
        {
            bool won = match.Winner == User;
            int coins = (won ? 400 : 150) + hotZoneBoundaries * 50;
            Profile.Data.Coins += coins;
            string extra = career ? "\n" + Profile.Data.Career.Record(won) : "";
            Profile.Save();
            string headline = match.Winner < 0 ? match.ResultText : teams[match.Winner].Name + " " + match.ResultText;
            var body = headline + $"\n+{coins} coins" + extra;
            System.Action home = () => Monetisation.MatchFinished(Home);
            if (Monetisation.Ads != null)
                ui.Dialog(won ? "You win!" : match.Winner < 0 ? "All square" : "Defeat", body, ("Main menu", home),
                    ("Double coins (ad)", () => Monetisation.Ads.ShowRewarded(ok =>
                    {
                        if (ok) { Profile.Data.Coins += coins; Profile.Save(); }
                        Home();
                    })));
            else ui.Dialog(won ? "You win!" : "Full time", body, ("Main menu", home));
        }

        // Interrupted by a dialog, a sim request or a declaration.
        bool Interrupted => ui.DialogOpen || simBalls > 0 || declareRequested;

        void SetStance(float x, float foot)
        {
            var b = world.Batter.Root;
            b.position = new Vector3(x, 0, 0.75f + foot * 0.45f);
            b.rotation = Quaternion.identity;
            world.Batter.BatPivot.localRotation = Quaternion.identity;
        }

        void Bat(float lift) => world.Batter.BatPivot.localRotation = Quaternion.Euler(lift, 0, 0);

        static bool OverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (!es) return false;
            var data = new PointerEventData(es) { position = screenPos };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            es.RaycastAll(data, hits);
            return hits.Count > 0;
        }

        // ------------------------------------------------------------------ batting
        // Left thumb: drag to move across the crease and onto the front or back foot.
        // Right thumb: hold to lift the bat, drag to aim (up = loft), release to swing.

        const float SwingTime = 0.12f;
        int moveFinger = -1, swingFinger = -1;
        Vector2 swingStart, swingNow;

        IEnumerator BatBall(int over)
        {
            View(new Vector3(0, 2.45f, -4.3f), new Vector3(0, 0.55f, 9), 50);
            world.Umpire.Root.gameObject.SetActive(true);
            // The keeper would stand between this camera and the batter.
            world.Fielders[0].Root.gameObject.SetActive(false);
            float bx = -0.45f, foot = 0, lift = 0, aim = 0;
            bool loft = false, held = false, swung = false;
            float releaseAt = -1;
            moveFinger = swingFinger = -1;
            SetStance(bx, foot);
            World.Place(world.Partner, new Vector3(1.1f, 0, 18.4f));
            message.text = "";
            hint.text = "Left thumb: move your feet     Right thumb: hold to lift, drag to aim (up = loft), let go to swing\nMouse/keys: WASD move, hold Space or right-click-side, arrows aim";

            var d = Ai.Bowl(rng.Next(3) == 0, SkillAi, rng, PaceScale);
            const float runUp = 1.8f;
            float t = -runUp, contact = d.TimeAtZ(Delivery.ContactZ), end = d.TimeAtZ(-1.5f);
            world.ResetTrail();

            while (t < end)
            {
                if (ui.DialogOpen) { yield return null; continue; }
                if (Interrupted && t < 0) yield break;
                t += Time.deltaTime;

                bool release = false;
                float w = Screen.width, h = Screen.height;
                foreach (var touch in ETouch.activeTouches)
                {
                    var p = touch.screenPosition;
                    if (touch.phase == TouchPhase.Began && !OverUI(p))
                    {
                        if (p.x < w / 2 && moveFinger < 0) moveFinger = touch.touchId;
                        else if (p.x >= w / 2 && swingFinger < 0 && !swung) { swingFinger = touch.touchId; swingStart = swingNow = p; held = true; }
                    }
                    bool ended = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled;
                    if (touch.touchId == moveFinger)
                    {
                        bx += touch.delta.x / h * 2.2f; foot += touch.delta.y / h * 5f;
                        if (ended) moveFinger = -1;
                    }
                    if (touch.touchId == swingFinger)
                    {
                        swingNow = p;
                        if (ended) { swingFinger = -1; release = true; }
                    }
                }
                if (Touchscreen.current == null || ETouch.activeTouches.Count == 0)
                {
                    var m = Mouse.current;
                    if (m != null && !swung)
                    {
                        var p = m.position.ReadValue();
                        if (m.leftButton.wasPressedThisFrame && !OverUI(p)) { swingStart = swingNow = p; held = true; swingFinger = 999; }
                        if (swingFinger == 999)
                        {
                            swingNow = p;
                            if (m.leftButton.wasReleasedThisFrame) { swingFinger = -1; release = true; }
                        }
                    }
                }
                var k = Keyboard.current;
                if (k != null)
                {
                    float dt = Time.deltaTime;
                    bx += ((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0)) * 1.4f * dt;
                    foot += ((k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)) * 4f * dt;
                    if (k.spaceKey.wasPressedThisFrame && !swung) held = true;
                    if (k.spaceKey.wasReleasedThisFrame) release = true;
                    if (k.leftArrowKey.isPressed) aim = Mathf.Max(-1, aim - 2.5f * dt);
                    if (k.rightArrowKey.isPressed) aim = Mathf.Min(1, aim + 2.5f * dt);
                    if (k.upArrowKey.wasPressedThisFrame) loft = !loft;
                }
                if (swingFinger >= 0)
                {
                    var drag = (swingNow - swingStart) / h;
                    aim = Mathf.Clamp(drag.x * 4f, -1, 1);
                    loft = drag.y > 0.08f;
                }

                if (!swung)
                {
                    bx = Mathf.Clamp(bx, -1.0f, 0.35f); foot = Mathf.Clamp(foot, -1, 1);
                    SetStance(bx, foot);
                    if (release && held) { swung = true; held = false; releaseAt = t; }
                }
                lift = Mathf.MoveTowards(lift, held ? 1 : 0, Time.deltaTime * 6);
                if (!swung) Bat(lift * 140);
                else Bat(Mathf.Lerp(140, -110, (t - releaseAt) / (SwingTime * 2)));
                if (held) message.text = loft ? "LOFT" : aim < -0.33f ? "LEG SIDE" : aim > 0.33f ? "OFF SIDE" : "STRAIGHT";
                else if (swung) message.text = "";

                if (t < 0)
                {
                    float u = 1 + t / runUp;
                    World.Place(world.Bowler, new Vector3(0.7f, 0, Mathf.Lerp(32, 19.3f, u)));
                    world.Bowler.ArmPivot.localRotation = Quaternion.Euler(-360 * Mathf.Clamp01(u * 3 - 2) + 180, 0, 0);
                    world.Ball.position = world.Bowler.Root.position + new Vector3(-0.25f, 1.9f, 0);
                    world.ResetTrail();
                }
                else world.Ball.position = d.At(t);

                if (swung && t >= releaseAt + SwingTime)
                {
                    var sw = new Swing { Played = true, TimingError = releaseAt + SwingTime - contact, BatterX = bx, Foot = foot, Aim = aim, Loft = loft };
                    var shot = Batting.Contact(d, sw, rng);
                    if (shot.Kind != ContactKind.Miss)
                    {
                        // Let the ball reach the bat before it leaves it.
                        while (t < contact) { t += Time.deltaTime; world.Ball.position = d.At(t); yield return null; }
                        yield return Struck(d, shot, over, Extra.None);
                        yield break;
                    }
                }
                yield return null;
            }
            yield return Finish(Batting.NoContact(d, bx), swung ? (releaseAt + SwingTime < contact ? "Too early" : "Missed") : "");
        }

        IEnumerator Struck(Delivery d, Shot shot, int over, Extra extra)
        {
            audioSrc.PlayOneShot(crack);
            world.Fielders[0].Root.gameObject.SetActive(true);
            var places = Fielding.Placement(over);
            var fp = Fielding.Resolve(shot, places, over, rng);
            var from = world.Ball.position;
            float dur = Mathf.Clamp(fp.Duration, 0.8f, 3.8f);
            float apex = fp.Aerial ? Mathf.Clamp(Vector3.Distance(from, fp.End) * 0.28f, 4, 24) : 0.15f;
            Vector3 f0 = fp.Fielder >= 0 ? places[fp.Fielder] : Vector3.zero;
            var camFrom = world.Cam.transform.position;
            message.text = shot.Kind == ContactKind.Perfect ? "PERFECT" : shot.Kind == ContactKind.Edge ? "EDGED" : "";
            for (float e = 0; e < dur; e += Time.deltaTime)
            {
                float u = e / dur, s = fp.Aerial ? u : 1 - (1 - u) * (1 - u);
                var p = Vector3.Lerp(from, fp.End, s);
                p.y = Mathf.Lerp(from.y, fp.Result.Out == Dismissal.Caught ? 1.5f : 0.07f, s) + apex * 4 * u * (1 - u);
                world.Ball.position = p;
                if (fp.Fielder >= 0) World.Place(world.Fielders[fp.Fielder], Vector3.Lerp(f0, fp.End, Mathf.SmoothStep(0, 1, u)));
                var cam = world.Cam.transform;
                cam.position = Vector3.Lerp(camFrom, new Vector3(0, 17, -16), Mathf.SmoothStep(0, 1, u * 2));
                cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(p - cam.position), 6 * Time.deltaTime);
                yield return null;
            }
            if (fp.HotZone && fp.Result.Runs >= 4 && match.Current.Team == User) hotZoneBoundaries++;
            var res = fp.Result;
            if (extra != Extra.None) { res.Extra = extra; res.Out = Dismissal.None; }
            yield return Finish(res, fp.HotZone && res.Runs >= 4 ? "HOT ZONE! " : "");
        }

        IEnumerator Finish(BallResult r, string note)
        {
            string text = r.Extra == Extra.Wide ? "WIDE" : r.Extra == Extra.NoBall ? "NO BALL" + (r.Runs > 0 ? $" +{r.Runs}" : "")
                : r.Out == Dismissal.Bowled ? "BOWLED!" : r.Out == Dismissal.Caught ? "CAUGHT!" : r.Out == Dismissal.LBW ? "LBW!"
                : r.Runs == 6 ? note + "SIX!" : r.Runs == 4 ? note + "FOUR!" : r.Runs == 0 ? (note == "" ? "Dot ball" : note)
                : r.Runs == 1 ? "1 run" : r.Runs + " runs";
            if (r.Runs >= 4 || r.Out != Dismissal.None) audioSrc.PlayOneShot(cheer);
            match.Apply(r);
            Refresh();
            message.text = text;
            yield return new WaitForSeconds(1.5f);
        }

        // ------------------------------------------------------------------ manual bowling

        int preferredType;

        IEnumerator BowlBall(int over)
        {
            View(new Vector3(-1.1f, 3.6f, 28.5f), new Vector3(0, 0.2f, 6), 42);
            SetStance(-0.45f, 0);
            World.Place(world.Partner, new Vector3(-1.1f, 0, 18.4f));
            World.Place(world.Bowler, new Vector3(0.7f, 0, 26));
            world.Bowler.ArmPivot.localRotation = Quaternion.identity;
            world.Ball.position = new Vector3(0.45f, 1, 26);
            world.ResetTrail();

            world.Umpire.Root.gameObject.SetActive(false);
            var pace = Ai.TypesFor(false);
            var spin = Ai.TypesFor(true);
            var types = new BallType[pace.Length + spin.Length];
            pace.CopyTo(types, 0); spin.CopyTo(types, pace.Length);
            int sel = 0;
            var aimAt = new Vector3(0.05f, 0.04f, 6f);
            var panel = ui.Box(BL, new Vector2(25, 25), new Vector2(560, 110 + pace.Length * 92), UI.Panel);
            ui.Label("PACE", 34, Top, new Vector2(-135, -15), new Vector2(250, 60), UI.Accent, panel.transform);
            ui.Label("SPIN", 34, Top, new Vector2(135, -15), new Vector2(250, 60), UI.Accent, panel.transform);
            var btns = new Image[types.Length];
            void Highlight() { for (int j = 0; j < btns.Length; j++) btns[j].color = j == sel ? UI.Accent : UI.ButtonBg; }
            for (int i = 0; i < types.Length; i++)
            {
                int idx = i;
                btns[i] = ui.Btn(Nice(types[i]), Top, new Vector2(i < pace.Length ? -135 : 135, -90 - (i < pace.Length ? i : i - pace.Length) * 92), new Vector2(255, 82), () =>
                {
                    sel = idx; Highlight();
                    if (types[idx] == BallType.Yorker) aimAt.z = 1.7f;
                    if (types[idx] == BallType.Bouncer) aimAt.z = 10.3f;
                }, null, panel.transform, 30).GetComponent<Image>();
            }
            Highlight();

            var meterBg = ui.Box(BR, new Vector2(-40, 30), new Vector2(120, 620), UI.Panel);
            ui.Box(Bottom, new Vector2(0, 600 * 0.72f + 10), new Vector2(104, 600 * 0.18f), new Color(0.2f, 0.85f, 0.35f, 0.55f), meterBg.transform);
            ui.Box(Bottom, new Vector2(0, 600 * 0.96f + 10), new Vector2(104, 600 * 0.04f), new Color(0.95f, 0.2f, 0.15f, 0.8f), meterBg.transform);
            var fill = ui.Box(Bottom, new Vector2(0, 10), new Vector2(64, 10), Color.white, meterBg.transform);
            bool holding = false;
            var pad = ui.Btn("HOLD\nTO\nBOWL", BR, new Vector2(-185, 30), new Vector2(260, 260), () => { }, UI.Accent);
            var trig = pad.gameObject.AddComponent<EventTrigger>();
            void On(EventTriggerType type, System.Action a)
            {
                var en = new EventTrigger.Entry { eventID = type };
                en.callback.AddListener(_ => a()); trig.triggers.Add(en);
            }
            On(EventTriggerType.PointerDown, () => holding = true);
            On(EventTriggerType.PointerUp, () => holding = false);
            message.text = "";
            hint.text = "Pick a delivery, drag on the pitch to choose where it lands, then hold and let go in the green\nRed is a no-ball";
            world.Marker.gameObject.SetActive(true);
            int lastPick = Mathf.Clamp(preferredType, 0, types.Length - 1);
            sel = lastPick; Highlight();

            void Cleanup()
            {
                foreach (var g in new[] { panel.gameObject, meterBg.gameObject, pad.gameObject }) if (g) Destroy(g);
                world.Marker.gameObject.SetActive(false);
            }

            float charge = 0; bool was = false;
            while (true)
            {
                if (Interrupted && !ui.DialogOpen) { Cleanup(); yield break; }
                if (ui.DialogOpen) { yield return null; continue; }
                var k = Keyboard.current;
                bool down = holding || (k != null && k.spaceKey.isPressed);
                if (!down)
                {
                    Vector2? point = null;
                    if (ETouch.activeTouches.Count > 0) point = ETouch.activeTouches[0].screenPosition;
                    else if (Mouse.current != null && Mouse.current.leftButton.isPressed) point = Mouse.current.position.ReadValue();
                    if (point.HasValue && !OverUI(point.Value))
                    {
                        var ray = world.Cam.ScreenPointToRay(point.Value);
                        if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float hit))
                        {
                            var p = ray.GetPoint(hit);
                            aimAt = new Vector3(Mathf.Clamp(p.x, -1.3f, 1.3f), 0.04f, Mathf.Clamp(p.z, 1f, 12f));
                        }
                    }
                }
                world.Marker.position = aimAt;
                if (down) { charge = Mathf.Min(1, charge + Time.deltaTime * 0.75f); was = true; }
                fill.rectTransform.sizeDelta = new Vector2(64, Mathf.Max(10, charge * 600));
                if (was && (!down || charge >= 1)) break;
                yield return null;
            }
            Cleanup();
            preferredType = sel;

            // Green (72-90%) is accurate; outside it the ball sprays; the top 4% oversteps.
            float miss = charge < 0.72f ? 0.72f - charge : Mathf.Max(0, charge - 0.9f) * 2;
            var extra = charge >= 0.96f ? Extra.NoBall : Extra.None;
            float line = aimAt.x + ((float)rng.NextDouble() * 2 - 1) * miss * 2.2f;
            float length = aimAt.z + ((float)rng.NextDouble() * 2 - 1) * miss * 7f;
            var d = new Delivery(types[sel], line, length, Mathf.Lerp(0.8f, 1f, charge));
            message.text = extra == Extra.NoBall ? "Overstepped!" : miss == 0 ? "Great release" : "";
            hint.text = "";

            for (float e = 0; e < 1.3f; e += Time.deltaTime)
            {
                float u = e / 1.3f;
                World.Place(world.Bowler, new Vector3(0.7f, 0, Mathf.Lerp(26, 19.3f, u)));
                world.Bowler.ArmPivot.localRotation = Quaternion.Euler(-360 * Mathf.Clamp01(u * 3 - 2) + 180, 0, 0);
                world.Ball.position = world.Bowler.Root.position + new Vector3(-0.25f, 1.9f, 0);
                world.ResetTrail();
                yield return null;
            }

            var swing = Ai.Bat(d, SkillAi, match.IsTest ? 0.06f : match.Format == Format.ODI ? 0.17f : 0.3f, rng);
            var shot = Batting.Contact(d, swing, rng);
            SetStance(Mathf.Clamp(swing.BatterX, -1, 0.35f), swing.Foot);
            float contact = d.TimeAtZ(Delivery.ContactZ), stop = shot.Kind == ContactKind.Miss ? d.TimeAtZ(-1.5f) : contact;
            float release = contact + swing.TimingError - SwingTime;
            for (float t = 0; t < stop; t += Time.deltaTime)
            {
                world.Ball.position = d.At(t);
                if (swing.Played) Bat(t < release ? Mathf.Clamp01((t - release + 0.3f) / 0.3f) * 140 : Mathf.Lerp(140, -110, (t - release) / (SwingTime * 2)));
                yield return null;
            }
            if (shot.Kind != ContactKind.Miss) yield return Struck(d, shot, over, extra);
            else
            {
                var r = Batting.NoContact(d, swing.BatterX);
                if (extra == Extra.NoBall) r = new BallResult { Extra = Extra.NoBall };
                yield return Finish(r, swing.Played ? "Beaten" : "Left alone");
            }
        }

        static string Nice(BallType t) => t switch
        {
            BallType.Slower => "Slower ball", BallType.OffBreak => "Off break", BallType.LegBreak => "Leg break",
            BallType.Inswing => "In-swinger", BallType.Outswing => "Out-swinger", _ => t.ToString(),
        };
    }
}
