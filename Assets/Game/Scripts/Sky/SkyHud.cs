using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>What the sky mode adds to the screen: score, lives, a crosshair with the target's health, a radar and arrows to foes out of view.</summary>
    public class SkyHud : MonoBehaviour
    {
        const float Sweep = 110, Dial = 230;

        static readonly Vector2 Mid = Vector2.one / 2, TopRight = Vector2.one, BottomRight = new(1, 0);

        readonly List<Image> blips = new(), arrows = new();
        readonly Image[] lives = new Image[3];
        RectTransform root, radar, heading, targetBar;
        TextMeshProUGUI score, chain;
        Image cross;
        Camera cam;
        Canvas canvas;
        RectTransform hints;
        bool byHand;
        float shownScore;

        void Awake()
        {
            cam = Camera.main;
            canvas = UiKit.Canvas("Langit", 6, transform);
            root = UiKit.Fill(canvas.transform, "Playing");

            var ribbon = UiKit.Box(root, "Score ribbon", TopRight, new(-40, -28), new(460, 118));
            ribbon.Paint(Palette.Ink.Alpha(0.85f), UiKit.Sweep);
            ribbon.pivot = new(0, 1);
            ribbon.localScale = new(-1, 1, 1);
            UiKit.Box(root, "Heading", TopRight, new(-56, -36), new(300, 28)).Write(Loc.T("SKOR", "SCORE"), 19, Palette.Gold, TextAlignmentOptions.Right, true).characterSpacing = 8;
            score = UiKit.Box(root, "Score", TopRight, new(-56, -60), new(420, 76)).Write("0", 62, Palette.Cream, TextAlignmentOptions.Right, true).Gild();
            chain = UiKit.Box(root, "Chain", TopRight, new(-56, -138), new(300, 40)).Write("", 32, Palette.Hijau, TextAlignmentOptions.Right, true);
            for (int i = 0; i < lives.Length; i++)
                lives[i] = UiKit.Box(root, "Life", Vector2.zero, new(470 + i * 36, 174), new(26, 26)).Paint(Palette.Hijau, UiKit.Diamond);

            cross = UiKit.Box(root, "Crosshair", Mid, Vector2.zero, new(46, 46)).Paint(Palette.Cream, UiKit.Ring);
            UiKit.Box(cross.transform, "Dot", Mid, Vector2.zero, new(6, 6)).Paint(Palette.Cream, UiKit.Round);
            targetBar = UiKit.Bar(root, "Target", Mid, new(0, -46), new(120, 11), Palette.Red);

            Radar();
            Keys();
            Tangan.I.Corner = UiKit.Box(root, "Player", new(0, 0.5f), new(40, 60), new(260, 195));
        }

        void Radar()
        {
            radar = UiKit.Box(root, "Radar", BottomRight, new(-76, 76), new(Dial, Dial));
            // The sun's clear middle is seven tenths as wide as the sun.
            UiKit.Box(radar, "Sun", Mid, Vector2.zero, Vector2.one * (Dial * 1.42f)).Paint(Palette.Gold, UiKit.Surya);
            UiKit.Fill(radar, "Dark").Paint(Palette.Ink.Alpha(0.85f), UiKit.Disc);
            UiKit.Box(radar, "Half", Mid, Vector2.zero, Vector2.one * (Dial / 2)).Paint(Palette.Cream.Alpha(0.16f), UiKit.Thin);
            heading = UiKit.Box(radar, "Heading", Mid, Vector2.zero, new(20, 22));
            heading.Paint(Palette.Hijau, UiKit.Arrow);
        }

        void Keys()
        {
            if (hints) Destroy(hints.gameObject);
            byHand = Tangan.Flying;
            var row = hints = UiKit.Box(root, "Keys", BottomRight, new(-76 - Dial - 76, 64), new(300, 226));
            var keys = byHand ? HandKeys : new (string key, string use)[]
            {
                (Loc.T("Kiri", "Left"), Loc.T("Sinar", "Beam")), (Loc.T("Kanan", "Right"), Loc.T("Percik / tendang", "Sparks / kick")), ("Q", Loc.T("Perisai", "Shield")), ("T", Loc.T("Kunci musuh", "Lock on")),
                ("E", Loc.T("Melesat", "Dash")), (Loc.T("Spasi / C", "Space / C"), Loc.T("Naik / turun", "Up / down")),
            };
            for (int i = 0; i < keys.Length; i++)
            {
                float y = (keys.Length - 1 - i) * 36;
                UiKit.Key(row, keys[i].key, BottomRight, new(-190, y), 26);
                UiKit.Box(row, keys[i].use, BottomRight, new(0, y - 2), new(178, 30)).Write(keys[i].use, 19, Palette.Cream);
            }
        }

        static (string key, string use)[] HandKeys => new[]
        {
            (Loc.T("Kepal", "Fist"), Loc.T("Sinar", "Beam")), (Loc.T("Cubit", "Pinch"), Loc.T("Percik / tendang", "Sparks / kick")), (Loc.T("2 jari", "2 fingers"), Loc.T("Melesat", "Dash")),
            (Loc.T("3 jari", "3 fingers"), Loc.T("Cai jahe", "Ginger brew")), (Loc.T("2 telapak", "2 palms"), Loc.T("Perisai", "Shield")), (Loc.T("2 kepal", "2 fists"), Loc.T("Hantam Bumi", "Earthbreaker")),
        };

        void LateUpdate()
        {
            root.gameObject.SetActive(GameManager.Playing);
            if (!GameManager.Playing) return;
            if (byHand != Tangan.Flying) Keys();
            var siege = Siege.I;
            shownScore = Mathf.MoveTowards(shownScore, siege.Score, Mathf.Max(400, siege.Score - shownScore) * 3 * Time.unscaledDeltaTime);
            score.text = Mathf.RoundToInt(shownScore).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            chain.text = siege.Chain > 1 ? $"x{siege.Chain}" : "";
            for (int i = 0; i < lives.Length; i++) lives[i].color = i < siege.Lives ? Palette.Hijau : Palette.Cream.Alpha(0.18f);

            var target = Flight.I.Target;
            cross.color = Flight.I.Spent ? Palette.Dusk : target != null ? Palette.Red : Palette.Cream.Alpha(0.85f);
            cross.rectTransform.localScale = Vector3.one * Mathf.Lerp(cross.rectTransform.localScale.x, target != null ? 0.8f : 1, 14 * Time.unscaledDeltaTime);
            targetBar.parent.gameObject.SetActive(target != null);
            if (target != null) UiKit.SetBar(targetBar, target.Share);
            Track();
        }

        /// <summary>Every foe gets a dot on the radar, and an arrow at the rim of the screen while it is out of view.</summary>
        void Track()
        {
            var from = PlayerController.I.transform.position;
            float yaw = CameraRig.I.Yaw;
            heading.localRotation = Quaternion.Euler(0, 0, yaw - PlayerController.I.transform.eulerAngles.y);
            int dots = 0, pointers = 0;
            foreach (var foe in EnemyDirector.I.Foes)
            {
                bool major = foe is Pasak or Penerbang { Title: not null };
                var way = Quaternion.Euler(0, -yaw, 0) * (foe.Core - from);
                var dot = Next(blips, dots++, radar, UiKit.Disc);
                dot.rectTransform.anchoredPosition = Vector2.ClampMagnitude(new Vector2(way.x, way.z) / Sweep, 0.94f) * (Dial / 2);
                dot.rectTransform.sizeDelta = Vector2.one * (major ? 18 : 10);
                dot.color = major ? Palette.Gold : Palette.Red;

                var view = cam.WorldToViewportPoint(foe.Core);
                if (view.z > 0 && view.x is > 0.02f and < 0.98f && view.y is > 0.02f and < 0.98f) continue;
                var local = cam.transform.InverseTransformPoint(foe.Core);
                var side = new Vector2(local.x, local.y).normalized;
                var arrow = Next(arrows, pointers++, root, UiKit.Arrow);
                var half = root.rect.size / 2 - new Vector2(330, 190);
                arrow.rectTransform.anchoredPosition = side * half;
                arrow.rectTransform.sizeDelta = Vector2.one * (major ? 40 : 28);
                arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(side.y, side.x) * Mathf.Rad2Deg - 90);
                arrow.color = (major ? Palette.Gold : Palette.Red).Alpha(0.9f);
            }
            for (int i = dots; i < blips.Count; i++) blips[i].gameObject.SetActive(false);
            for (int i = pointers; i < arrows.Count; i++) arrows[i].gameObject.SetActive(false);
        }

        static Image Next(List<Image> pool, int index, Transform parent, Sprite sprite)
        {
            if (index == pool.Count) pool.Add(UiKit.Box(parent, "Foe", Mid, Vector2.zero, Vector2.one).Paint(Color.white, sprite));
            pool[index].gameObject.SetActive(true);
            return pool[index];
        }
    }
}
