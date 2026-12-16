using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Cricket
{
    /// Small uGUI builder. Positions are in a 1920x1080 reference space, relative to an anchor.
    public class UI
    {
        public static readonly Color Panel = new Color(0.04f, 0.07f, 0.13f, 0.82f);
        public static readonly Color Accent = new Color(1f, 0.72f, 0.08f);
        public static readonly Color ButtonBg = new Color(0.11f, 0.18f, 0.32f, 0.94f);

        readonly RectTransform safe;
        RectTransform screen, dialog;
        readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        readonly Sprite round;

        public bool DialogOpen => dialog != null;

        public UI()
        {
            var go = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (!UnityEngine.Object.FindAnyObjectByType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            safe = Rect("Safe", go.transform);
            var a = Screen.safeArea;
            safe.anchorMin = new Vector2(a.xMin / Screen.width, a.yMin / Screen.height);
            safe.anchorMax = new Vector2(a.xMax / Screen.width, a.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            round = MakeRounded();
        }

        static Sprite MakeRounded()
        {
            const int n = 64, r = 22;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(r - x, x - (n - 1 - r), 0), dy = Mathf.Max(r - y, y - (n - 1 - r), 0);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy))));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        /// Replaces the current screen with an empty one.
        public void NewScreen(string name)
        {
            if (screen) { screen.gameObject.SetActive(false); UnityEngine.Object.Destroy(screen.gameObject); }
            screen = Rect(name, safe);
            screen.anchorMin = Vector2.zero; screen.anchorMax = Vector2.one;
            screen.offsetMin = screen.offsetMax = Vector2.zero;
            screen.SetAsFirstSibling();
        }

        RectTransform Place(string name, Vector2 anchor, Vector2 pos, Vector2 size, Transform parent)
        {
            var rt = Rect(name, parent ? parent : screen);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public Image Box(Vector2 anchor, Vector2 pos, Vector2 size, Color c, Transform parent = null)
        {
            var img = Place("Box", anchor, pos, size, parent).gameObject.AddComponent<Image>();
            img.sprite = round; img.type = Image.Type.Sliced; img.color = c; img.raycastTarget = false;
            return img;
        }

        public Text Label(string text, int size, Vector2 anchor, Vector2 pos, Vector2 box, Color? c = null, Transform parent = null)
        {
            var t = Place("Label", anchor, pos, box, parent).gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter; t.color = c ?? Color.white; t.raycastTarget = false;
            return t;
        }

        public Button Btn(string text, Vector2 anchor, Vector2 pos, Vector2 size, Action click, Color? c = null, Transform parent = null, int fontSize = 34)
        {
            var img = Box(anchor, pos, size, c ?? ButtonBg, parent);
            img.name = "Button: " + text;
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => click());
            var t = Label(text, fontSize, Vector2.one / 2, Vector2.zero, size - new Vector2(16, 8), null, img.transform);
            if (c == Accent) t.color = new Color(0.08f, 0.06f, 0);
            return b;
        }

        public void Dialog(string title, string body, params (string label, Action act)[] buttons)
        {
            CloseDialog();
            dialog = Rect("Dialog", safe);
            dialog.anchorMin = Vector2.zero; dialog.anchorMax = Vector2.one;
            dialog.offsetMin = dialog.offsetMax = Vector2.zero;
            var shade = dialog.gameObject.AddComponent<Image>();
            shade.color = new Color(0, 0, 0, 0.6f);
            var mid = Vector2.one / 2;
            var panel = Box(mid, Vector2.zero, new Vector2(1000, 520), Panel, dialog).transform;
            Label(title, 56, mid, new Vector2(0, 165), new Vector2(940, 90), Accent, panel);
            Label(body, 36, mid, new Vector2(0, 20), new Vector2(900, 210), null, panel);
            float w = 920f / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                var act = buttons[i].act;
                Btn(buttons[i].label, mid, new Vector2((i - (buttons.Length - 1) / 2f) * w, -175), new Vector2(w - 30, 100),
                    () => { CloseDialog(); act?.Invoke(); }, i == 0 ? Accent : (Color?)null, panel);
            }
        }

        public void CloseDialog()
        {
            if (!dialog) return;
            dialog.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(dialog.gameObject);
            dialog = null;
        }
    }
}
