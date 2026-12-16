using System.Collections.Generic;
using Cricket.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Cricket
{
    /// A low-poly person built from primitives. Replace with rigged models when there is real art.
    public class Figure
    {
        public Transform Root, ArmPivot, BatPivot;
        public readonly List<Renderer> Skin = new List<Renderer>(), Shirt = new List<Renderer>(), Legs = new List<Renderer>();
        public Renderer Helmet, Blade, Decal;

        public void Dress(Color skin, Color shirt, Color trousers, Color helmet)
        {
            foreach (var r in Skin) r.material.color = skin;
            foreach (var r in Shirt) r.material.color = shirt;
            foreach (var r in Legs) r.material.color = trousers;
            Helmet.material.color = helmet;
        }
    }

    public class World
    {
        public Camera Cam;
        public Figure Batter, Partner, Bowler, Umpire;
        public Figure[] Fielders = new Figure[9];
        public Transform Ball, Marker;
        Renderer ball, pitch, seats;
        Light sun;
        TrailRenderer trail;
        readonly Transform root = new GameObject("World").transform;
        readonly Material baseMat = Resources.Load<Material>("BaseLit");
        readonly List<Renderer> zoneArcs = new List<Renderer>();

        GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, float smooth = 0.2f)
        {
            var g = GameObject.CreatePrimitive(t);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>();
            r.material = new Material(baseMat);
            r.material.color = c; r.material.SetFloat("_Smoothness", smooth);
            return g;
        }

        public World()
        {
            var camGo = Camera.main ? Camera.main.gameObject : new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Cam = camGo.GetComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.farClipPlane = 400;
            Cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional) sun = l;
            if (!sun) { sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; }
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);

            var vol = new GameObject("Look").AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = p.Add<Bloom>(true); bloom.intensity.Override(0.55f); bloom.threshold.Override(1.05f);
            p.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            var ca = p.Add<ColorAdjustments>(true); ca.saturation.Override(14); ca.contrast.Override(10);
            p.Add<Vignette>(true).intensity.Override(0.22f);
            vol.profile = p;

            BuildGround();
            Batter = Person("Batter", true); Partner = Person("Partner", true);
            Bowler = Person("Bowler", false); Umpire = Person("Umpire", false);
            for (int i = 0; i < Fielders.Length; i++) Fielders[i] = Person("Fielder " + i, false);

            var b = Prim(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one * 0.13f, Color.red, 0.75f);
            b.name = "Ball"; Ball = b.transform; ball = b.GetComponent<Renderer>();
            trail = b.AddComponent<TrailRenderer>();
            trail.time = 0.22f; trail.startWidth = 0.1f; trail.endWidth = 0;
            trail.material = new Material(baseMat);

            var m = Prim(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.6f, 0.01f, 0.6f), new Color(1f, 0.82f, 0.1f));
            m.name = "Pitch marker"; Marker = m.transform; m.SetActive(false);
        }

        void BuildGround()
        {
            var mid = Fielding.Middle;
            Prim(PrimitiveType.Cylinder, root, mid + Vector3.down * 0.55f, new Vector3(260, 0.5f, 260), new Color(0.2f, 0.42f, 0.14f), 0);
            var turf = Prim(PrimitiveType.Cylinder, root, mid + Vector3.down * 0.5f, new Vector3(142, 0.5f, 142), Color.white, 0);
            var tex = new Texture2D(256, 256);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    bool stripe = (x / 16) % 2 == 0;
                    float n = Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.06f;
                    tex.SetPixel(x, y, (stripe ? new Color(0.27f, 0.56f, 0.17f) : new Color(0.22f, 0.48f, 0.13f)) + new Color(n, n, 0));
                }
            tex.Apply();
            turf.GetComponent<Renderer>().material.mainTexture = tex;

            pitch = Prim(PrimitiveType.Cube, root, new Vector3(0, 0.0f, 10.06f), new Vector3(3.05f, 0.03f, 23f), Color.white, 0).GetComponent<Renderer>();
            foreach (float z in new[] { 0f, 1.22f, 18.9f, 20.12f })
                Prim(PrimitiveType.Cube, root, new Vector3(0, 0.02f, z), new Vector3(2.64f, 0.02f, 0.05f), Color.white, 0);
            foreach (float z in new[] { 0f, 20.12f })
            {
                for (int i = -1; i <= 1; i++)
                    Prim(PrimitiveType.Cylinder, root, new Vector3(i * 0.095f, 0.355f, z), new Vector3(0.04f, 0.355f, 0.04f), new Color(0.95f, 0.8f, 0.45f));
                Prim(PrimitiveType.Cube, root, new Vector3(0, 0.73f, z), new Vector3(0.23f, 0.025f, 0.03f), new Color(0.8f, 0.2f, 0.1f));
            }

            for (int i = 0; i < 120; i++)
            {
                float a = i * 3f;
                var seg = Prim(PrimitiveType.Cube, root, Fielding.At(a, Fielding.Rope) + Vector3.up * 0.08f, new Vector3(3.45f, 0.16f, 0.35f), Color.white);
                seg.transform.rotation = Quaternion.Euler(0, a, 0);
                zoneArcs.Add(seg.GetComponent<Renderer>());
            }

            var stands = new GameObject("Stands").transform; stands.SetParent(root);
            var seatTex = new Texture2D(128, 32) { filterMode = FilterMode.Point };
            var rng = new System.Random(3);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 128; x++)
                    seatTex.SetPixel(x, y, rng.NextDouble() < 0.55 ? Color.white : Color.HSVToRGB((float)rng.NextDouble(), 0.65f, 0.95f));
            seatTex.Apply();
            var seatMat = new Material(baseMat) { mainTexture = seatTex };
            for (int tier = 0; tier < 4; tier++)
                for (int i = 0; i < 40; i++)
                {
                    float a = i * 9f;
                    var s = Prim(PrimitiveType.Cube, stands, Fielding.At(a, 76 + tier * 5) + Vector3.up * (1.5f + tier * 3.2f), new Vector3(13f + tier, 3.2f + tier * 0.2f, 5.2f), Color.white, 0);
                    s.transform.rotation = Quaternion.Euler(0, a, 0);
                    var r = s.GetComponent<Renderer>();
                    r.sharedMaterial = seatMat;
                    seats = r;
                }
            for (int i = 0; i < 4; i++)
            {
                var at = Fielding.At(45 + i * 90, 98);
                Prim(PrimitiveType.Cylinder, root, at + Vector3.up * 19, new Vector3(1.2f, 19, 1.2f), new Color(0.7f, 0.72f, 0.75f), 0.6f);
                var lamp = Prim(PrimitiveType.Cube, root, at + Vector3.up * 39, new Vector3(9, 4.5f, 1), Color.white);
                lamp.transform.rotation = Quaternion.Euler(0, 45 + i * 90, 0);
                var lm = lamp.GetComponent<Renderer>().material;
                lm.EnableKeyword("_EMISSION"); lm.SetColor("_EmissionColor", new Color(3, 3, 2.6f));
            }
        }

        Figure Person(string name, bool batting)
        {
            var f = new Figure { Root = new GameObject(name).transform };
            f.Root.SetParent(root);
            var t = f.Root;
            for (int side = -1; side <= 1; side += 2)
            {
                f.Legs.Add(Prim(PrimitiveType.Capsule, t, new Vector3(side * 0.12f, 0.43f, 0), new Vector3(0.17f, 0.43f, 0.19f), Color.white).GetComponent<Renderer>());
                if (batting) Prim(PrimitiveType.Cube, t, new Vector3(side * 0.12f, 0.32f, 0.12f), new Vector3(0.19f, 0.6f, 0.1f), new Color(0.96f, 0.96f, 0.93f));
            }
            f.Shirt.Add(Prim(PrimitiveType.Capsule, t, new Vector3(0, 1.14f, 0), new Vector3(0.42f, 0.36f, 0.27f), Color.white).GetComponent<Renderer>());
            f.Skin.Add(Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.64f, 0), new Vector3(0.25f, 0.28f, 0.25f), Color.white).GetComponent<Renderer>());
            f.Helmet = Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.74f, -0.02f), new Vector3(0.29f, 0.19f, 0.31f), Color.white, 0.7f).GetComponent<Renderer>();
            f.ArmPivot = new GameObject("Arm").transform;
            f.ArmPivot.SetParent(t, false); f.ArmPivot.localPosition = new Vector3(0.25f, 1.38f, 0);
            f.Skin.Add(Prim(PrimitiveType.Capsule, f.ArmPivot, new Vector3(0, -0.32f, 0), new Vector3(0.12f, 0.34f, 0.12f), Color.white).GetComponent<Renderer>());
            f.Skin.Add(Prim(PrimitiveType.Capsule, t, new Vector3(-0.28f, 1.07f, 0), new Vector3(0.12f, 0.34f, 0.12f), Color.white).GetComponent<Renderer>());
            if (batting)
            {
                f.BatPivot = new GameObject("Bat").transform;
                f.BatPivot.SetParent(t, false); f.BatPivot.localPosition = new Vector3(Batting.BatOffset, 0.95f, 0.15f);
                Prim(PrimitiveType.Cylinder, f.BatPivot, new Vector3(0, -0.13f, 0), new Vector3(0.04f, 0.14f, 0.04f), new Color(0.12f, 0.12f, 0.14f));
                f.Blade = Prim(PrimitiveType.Cube, f.BatPivot, new Vector3(0, -0.57f, 0), new Vector3(0.11f, 0.6f, 0.05f), Color.white, 0.45f).GetComponent<Renderer>();
                // The decal sits on the back of the blade, which faces the batting camera.
                f.Decal = Prim(PrimitiveType.Quad, f.BatPivot, new Vector3(0, -0.55f, -0.028f), new Vector3(0.1f, 0.42f, 1), Color.white).GetComponent<Renderer>();
            }
            return f;
        }

        static Texture2D DecalTexture(string name, Color c, Color wood)
        {
            var t = new Texture2D(32, 128);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 32; x++)
                {
                    float u = x / 31f - 0.5f, v = y / 127f - 0.5f; bool on = false;
                    switch (name)
                    {
                        case "Stripe": on = Mathf.Abs(u) < 0.14f; break;
                        case "Chevron": on = Mathf.Repeat(v * 5 + Mathf.Abs(u) * 2, 1) < 0.4f; break;
                        case "Bolt": on = Mathf.Abs(u - (Mathf.PingPong(v * 3 + 2, 0.6f) - 0.3f)) < 0.15f; break;
                        case "Star":
                            float py = v * 4, ang = Mathf.Atan2(u, py), rad = Mathf.Sqrt(u * u + py * py);
                            on = rad < 0.27f + 0.17f * Mathf.Cos(5 * ang); break;
                    }
                    t.SetPixel(x, y, on ? c : wood);
                }
            t.Apply();
            return t;
        }

        public void Dress(int batTeam, int bowlTeam, Team[] teams, int userTeam)
        {
            Color skin = Profile.Equipped(Slot.Skin).A;
            void Kit(Figure f, int side)
            {
                var team = teams[side];
                Color shirt = team.Shirt, legs = team.Trousers, helmet = team.Shirt;
                var outfit = Profile.Equipped(Slot.Outfit);
                if (side == userTeam && outfit.Name != "Team kit") { shirt = outfit.A; legs = outfit.B; }
                var h = Profile.Equipped(Slot.Helmet);
                if (side == userTeam && h.Name != "Team") helmet = h.A;
                f.Dress(side == userTeam ? skin : new Color(0.66f, 0.43f, 0.28f), shirt, legs, helmet);
                if (f.Blade)
                {
                    Color wood = side == userTeam ? Profile.Equipped(Slot.Bat).A : new Color(0.89f, 0.75f, 0.55f);
                    f.Blade.material.color = wood;
                    var d = Profile.Equipped(Slot.Decal);
                    f.Decal.enabled = side == userTeam && d.Name != "None";
                    f.Decal.material.mainTexture = DecalTexture(d.Name, d.A, wood);
                }
            }
            Kit(Batter, batTeam); Kit(Partner, batTeam); Kit(Bowler, bowlTeam);
            foreach (var f in Fielders) Kit(f, bowlTeam);
            Umpire.Dress(new Color(0.8f, 0.6f, 0.5f), Color.white, Color.black, Color.white);

            ball.material.color = Profile.Equipped(Slot.Ball).A;
            trail.material.color = ball.material.color;
            pitch.material.color = Profile.Equipped(Slot.Pitch).A;
            var st = Profile.Equipped(Slot.Stadium);
            Cam.backgroundColor = st.A;
            seats.sharedMaterial.color = Color.Lerp(st.B, Color.white, 0.35f);
            bool dark = st.A.grayscale < 0.2f;
            sun.intensity = dark ? 1.1f : 1.6f;
            sun.color = st.Name == "Golden hour" ? new Color(1f, 0.78f, 0.55f) : Color.white;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = dark ? new Color(0.32f, 0.35f, 0.45f) : new Color(0.55f, 0.58f, 0.62f);
        }

        public void SetOver(int over)
        {
            var places = Fielding.Placement(over);
            Fielders[0].Root.gameObject.SetActive(true);
            for (int i = 0; i < Fielders.Length; i++) Place(Fielders[i], places[i]);
            for (int i = 0; i < zoneArcs.Count; i++)
                zoneArcs[i].material.color = Fielding.RopeAt(i * 3f, over) < Fielding.Rope ? new Color(1f, 0.72f, 0.05f) : Color.white;
            foreach (Transform t in root) if (t.name == "Hot zone") Object.Destroy(t.gameObject);
            foreach (var z in Fielding.HotZones(over))
                for (float a = z - Fielding.HotZoneHalfWidth + 1.5f; a < z + Fielding.HotZoneHalfWidth; a += 3f)
                {
                    var g = Prim(PrimitiveType.Cube, root, Fielding.At(a, Fielding.Rope - Fielding.HotZoneCut) + Vector3.up * 0.06f, new Vector3(2.95f, 0.12f, 0.4f), new Color(1f, 0.72f, 0.05f));
                    g.name = "Hot zone"; g.transform.rotation = Quaternion.Euler(0, a, 0);
                }
        }

        public static void Place(Figure f, Vector3 pos)
        {
            f.Root.position = pos;
            var look = new Vector3(0, 0, 3) - pos; look.y = 0;
            if (look.sqrMagnitude > 0.01f) f.Root.rotation = Quaternion.LookRotation(look);
        }

        public void ResetTrail() => trail.Clear();
    }
}
