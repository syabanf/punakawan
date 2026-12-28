using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>Builds the few UI shapes the game uses. Sizes are in a 1920x1080 frame.</summary>
    public static class UiKit
    {
        static Sprite round, soft, edge, ring, thin, disc, diamond, frame, arrow, panel, plate, plateEdge, sweep, band, gloss, surya;

        public static Sprite Round => round ??= Shape((d, r) => Mathf.Clamp01(r - d), 64, 30, true);
        public static Sprite Soft => soft ??= Shape((d, r) => Mathf.Pow(Mathf.Clamp01(1 - d / r), 1.6f), 128, 63, false);
        /// <summary>Clear in the middle, full at the rim.</summary>
        public static Sprite Edge => edge ??= Shape((d, r) => Mathf.SmoothStep(0, 1, (d / r - 0.55f) * 1.2f), 128, 63, false);
        public static Sprite Ring => ring ??= Shape((d, r) => Mathf.Clamp01(r - d) * Mathf.Clamp01(d - r + 7), 64, 30, false);

        /// <summary>A fine circle for large medallions, and the disc that fills or masks one.</summary>
        public static Sprite Thin => thin ??= Shape((d, r) => Mathf.Clamp01(r - d) * Mathf.Clamp01(d - r + 9), 256, 126, false);
        public static Sprite Disc => disc ??= Shape((d, r) => Mathf.Clamp01(r - d), 256, 126, false);
        public static Sprite Diamond => diamond ??= Shape((d, r) => Mathf.Clamp01(r - d), 64, 31, false, true);
        /// <summary>The outline that goes with <see cref="Round"/>.</summary>
        public static Sprite Frame => frame ??= Shape((d, r) => Mathf.Clamp01(r - d) * Mathf.Clamp01(d - r + 4), 64, 30, true);

        /// <summary>A slim triangle that points up.</summary>
        public static Sprite Arrow => arrow ??= Draw((x, y) => Mathf.Clamp01((30 - y) * 0.45f - Mathf.Abs(x)) * Mathf.Clamp01(y + 30 - Mathf.Max(0, 10 - Mathf.Abs(x))), 64, false);

        /// <summary>A dark board with bitten corners inside a double gold line. Its colours are its own: paint it white.</summary>
        public static Sprite Panel => panel ??= Draw(128, 128, 32, 32, (x, y) =>
        {
            x = Mathf.Abs(x);
            y = Mathf.Abs(y);
            float inside = Mathf.Min(62 - Mathf.Max(x, y), new Vector2(62 - x, 62 - y).magnitude - 17);
            float line = Mathf.Clamp01(inside) * Mathf.Clamp01(3 - inside);
            float hair = Mathf.Clamp01(inside - 7) * Mathf.Clamp01(9 - inside) * 0.45f;
            float gold = Mathf.Max(line, hair);
            return Color.Lerp(Palette.Ink, Palette.Gold, gold).Alpha(Mathf.Clamp01(inside) * Mathf.Lerp(0.9f, 1, gold));
        });

        /// <summary>A slab with spear-shaped ends, lit from above, and its outline.</summary>
        public static Sprite Plate => plate ??= Draw(128, 64, 28, 0, (x, y) => Color.Lerp(Color.white, Color.gray, 0.55f * (0.5f - y / 64)).Alpha(Mathf.Clamp01(Spear(x, y))));
        public static Sprite PlateEdge => plateEdge ??= Draw(128, 64, 28, 0, (x, y) => Color.white.Alpha(Mathf.Clamp01(Spear(x, y)) * Mathf.Clamp01(2.6f - Spear(x, y))));

        /// <summary>Full on the left and gone on the right; full in the middle and gone at both ends.</summary>
        public static Sprite Sweep => sweep ??= Draw(128, 4, 0, 0, (x, _) => Color.white.Alpha(Mathf.SmoothStep(1, 0, x / 126 + 0.5f)));
        public static Sprite Band => band ??= Draw(128, 4, 0, 0, (x, _) => Color.white.Alpha(Mathf.SmoothStep(1, 0, Mathf.Abs(x) / 63)));
        /// <summary>The rounded look of a filled bar.</summary>
        public static Sprite Gloss => gloss ??= Draw(4, 32, 0, 0, (_, y) => Color.Lerp(Color.white, Color.black, y > 5 ? 0 : 0.5f * (5 - y) / 21));

        /// <summary>A sun of sixteen flames around a beaded ring, like those carved on temple ceilings. Clear in the middle.</summary>
        public static Sprite Surya => surya ??= Draw(384, 384, 0, 0, (x, y) =>
        {
            float far = Mathf.Sqrt(x * x + y * y), turn = Mathf.Atan2(y, x) / (2 * Mathf.PI);
            float Tooth(float count) => 1 - 2 * Mathf.Abs(Mathf.Repeat(turn * count, 1) - 0.5f);
            float flame = 148 + 40 * Mathf.Pow(Tooth(16), 1.5f), petal = 148 + 18 * Mathf.Sqrt(Tooth(32));
            float ring = Mathf.Clamp01(far - 131) * Mathf.Clamp01(149 - far);
            float bead = Mathf.Clamp01(5.5f - new Vector2(far - 140, (Mathf.Repeat(turn * 48, 1) - 0.5f) * 18).magnitude);
            float shade = far > 149 ? Mathf.Lerp(0.95f, 0.5f, (far - 149) / 38) * (far < petal ? 1 : 0.8f) : Mathf.Lerp(0.42f, 1.1f, bead);
            float body = Mathf.Max(ring, Mathf.Clamp01(far - 148) * Mathf.Clamp01(Mathf.Max(flame, petal) - far));
            return new Color(shade, shade, shade, body);
        });

        /// <summary>Pixels to the rim of a 128 by 64 slab whose short ends come to a point.</summary>
        static float Spear(float x, float y) => Mathf.Min(31 - Mathf.Abs(y), (63 - Mathf.Abs(x) - Mathf.Abs(y) * 0.6f) * 0.86f);

        static Sprite Shape(Func<float, float, float> alpha, int size, float radius, bool sliced, bool diamond = false) =>
            Draw((x, y) => alpha(diamond ? Mathf.Abs(x) + Mathf.Abs(y) : Mathf.Sqrt(x * x + y * y), radius), size, sliced);

        /// <summary>A white picture whose opacity is a function of the distance from its middle in pixels.</summary>
        static Sprite Draw(Func<float, float, float> alpha, int size, bool sliced) =>
            Draw(size, size, sliced ? size / 2 - 1 : 0, sliced ? size / 2 - 1 : 0, (x, y) => Color.white.Alpha(alpha(x, y)));

        /// <summary>A picture from a function of the offset from its middle. The borders keep their size when it is stretched.</summary>
        static Sprite Draw(int width, int height, int side, int cap, Func<float, float, Color> colour)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colour(i % width - (width - 1) / 2f, i / width - (height - 1) / 2f);
            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect, new Vector4(side, cap, side, cap));
            // The static fields outlive a play session in the Editor, so the images must too.
            tex.hideFlags = sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        public static Canvas Canvas(string name, int order, Transform parent)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            return c;
        }

        /// <summary>A rect pinned to one anchor point; position is the offset from it, pivot equals the anchor.</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = at;
            r.sizeDelta = size;
            return r;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var r = Box(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
            r.anchorMax = Vector2.one;
            r.pivot = Vector2.one / 2;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        public static Image Paint(this RectTransform r, Color color, Sprite sprite = null, float corner = 1)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.color = color;
            i.sprite = sprite;
            i.raycastTarget = false;
            if (sprite && sprite.border != Vector4.zero)
            {
                i.type = Image.Type.Sliced;
                i.pixelsPerUnitMultiplier = corner;
            }
            return i;
        }

        public static TextMeshProUGUI Write(this RectTransform r, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left, bool title = false)
        {
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = title ? GameAssets.I.titleFont : GameAssets.I.bodyFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Large lettering that runs from cream to gold.</summary>
        public static TextMeshProUGUI Gild(this TextMeshProUGUI text)
        {
            text.color = Color.white;
            text.enableVertexGradient = true;
            text.colorGradient = new VertexGradient(Palette.Cream, Palette.Cream, Palette.Gold, Palette.Gold);
            return text;
        }

        /// <summary>A horizontal bar, with a gold frame if asked. Returns the part whose width shows the value.</summary>
        public static RectTransform Bar(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, Color color, bool framed = false)
        {
            var back = Box(parent, name, anchor, at, size);
            back.Paint((framed ? Palette.Gold : Palette.Ink).Alpha(0.8f));
            if (framed)
            {
                var well = Fill(back, "Well");
                well.offsetMin = Vector2.one * 2;
                well.offsetMax = -Vector2.one * 2;
                well.Paint(Palette.Ink);
            }
            var fill = Fill(back, "Fill");
            fill.offsetMin = Vector2.one * 3;
            fill.offsetMax = -Vector2.one * 3;
            fill.Paint(color, Gloss);
            if (framed) Stones(back, size.y * 1.15f);
            return fill;
        }

        /// <summary>A gold stone on each end of a bar or button.</summary>
        static Image[] Stones(RectTransform on, float size)
        {
            var stones = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                var stone = Box(on, "Stone", new(i, 0.5f), Vector2.zero, Vector2.one * size);
                stone.pivot = Vector2.one / 2;
                stones[i] = stone.Paint(Palette.Gold, Diamond);
                Box(stone, "Heart", Vector2.one / 2, Vector2.zero, Vector2.one * size * 0.5f).Paint(Palette.Ink, Diamond);
            }
            return stones;
        }

        /// <summary>A key cap with its letter.</summary>
        public static RectTransform Key(Transform parent, string key, Vector2 anchor, Vector2 at, float height = 30)
        {
            var cap = Box(parent, "Key " + key, anchor, at, new Vector2(Mathf.Max(1, 0.6f + key.Length * 0.36f) * height, height));
            cap.Paint(Palette.Ink.Alpha(0.92f), Round, 120 / height);
            Fill(cap, "Rim").Paint(Palette.Gold.Alpha(0.85f), Frame, 120 / height);
            Fill(cap, "Letter").Write(key, height * 0.56f, Palette.Cream, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            return cap;
        }

        /// <summary>A gold line that ends in a small stone.</summary>
        public static void Rule(Transform parent, Vector2 anchor, Vector2 at, float width)
        {
            var line = Box(parent, "Rule", anchor, at, new Vector2(width, 2));
            line.Paint(Palette.Gold.Alpha(0.75f));
            var end = Box(line, "Stone", new Vector2(anchor.x, 0.5f), Vector2.zero, new Vector2(12, 12));
            end.pivot = Vector2.one / 2;
            end.Paint(Palette.Gold, Diamond);
        }

        public static void SetBar(RectTransform fill, float share)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(share), 1);
            fill.gameObject.SetActive(share > 0.02f);
        }

        public static Button Button(Transform parent, string label, Vector2 anchor, Vector2 at, Vector2 size, UnityAction onClick, bool primary = false)
        {
            var r = Box(parent, label, anchor, at, size);
            var plate = r.Paint(Color.white, Plate);
            plate.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => Audio.Play(Sfx.Click, 0.6f));
            b.onClick.AddListener(onClick);
            var edge = Fill(r, "Edge").Paint(Palette.Gold, PlateEdge);
            var text = Fill(r, "Label").Write(label, 26, Palette.Cream, TextAlignmentOptions.Center);
            text.margin = new Vector4(16, 0, 16, 0);
            r.gameObject.AddComponent<Tombol>().Dress(b, plate, edge, Stones(r, 24), text, primary ? Palette.Maroon.Alpha(0.95f) : Palette.Ink.Alpha(0.78f));
            return b;
        }

        public static Slider Slider(Transform parent, string label, Vector2 at, float value, float max, UnityAction<float> changed)
        {
            var mid = new Vector2(0.5f, 0.5f);
            Box(parent, label, mid, at + new Vector2(-170, 0), new Vector2(260, 40)).Write(label, 24, Palette.Cream);
            var r = Box(parent, label + " slider", mid, at + new Vector2(130, 0), new Vector2(300, 28));
            var track = Fill(r, "Track");
            track.offsetMin = new Vector2(0, 9);
            track.offsetMax = new Vector2(0, -9);
            track.Paint(Palette.Cream.Alpha(0.2f)).raycastTarget = true;
            var fill = Fill(track, "Fill");
            fill.Paint(Palette.Gold, Gloss);
            var knob = Box(Fill(r, "Knob area"), "Knob", mid, Vector2.zero, new Vector2(30, 2));
            var knobImage = knob.Paint(Palette.Cream, Diamond);
            knobImage.raycastTarget = true;
            var s = r.gameObject.AddComponent<Slider>();
            s.fillRect = fill;
            s.handleRect = knob;
            s.targetGraphic = knobImage;
            s.maxValue = max;
            s.value = value;
            s.onValueChanged.AddListener(changed);
            return s;
        }
    }
}
