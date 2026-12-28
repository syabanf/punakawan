using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>What to do while fishing, the strain on the line, and how far out the fish is.</summary>
    public class FishingPanel : MonoBehaviour
    {
        const float Width = 460;

        Fishing fishing;
        CanvasGroup group;
        RectTransform box, bars, strain, fish;
        Image strainFill;
        TextMeshProUGUI words;

        public static void Build(RectTransform root)
        {
            var frame = UiKit.Fill(root, "Fishing");
            var panel = frame.gameObject.AddComponent<FishingPanel>();
            panel.group = frame.gameObject.AddComponent<CanvasGroup>();
            Vector2 bottom = new(0.5f, 0), middle = new(0.5f, 0.5f), left = new(0, 0.5f);
            panel.box = UiKit.Box(frame, "Box", bottom, new(0, 250), new(620, 56));
            panel.box.Paint(Palette.Ink.Alpha(0.9f), UiKit.Band);
            panel.words = UiKit.Fill(panel.box, "Words").Write("", 24, Palette.Cream, TextAlignmentOptions.Center);

            panel.bars = UiKit.Box(frame, "Bars", bottom, new(0, 320), new(Width, 60));
            panel.strain = UiKit.Bar(panel.bars, "Strain", new(0.5f, 0), Vector2.zero, new(Width, 22), Palette.Hijau, true);
            panel.strainFill = panel.strain.GetComponent<Image>();
            // The last fifth is where the line breaks.
            UiKit.Box(panel.strain.parent, "Limit", new(0.8f, 0.5f), Vector2.zero, new(3, 22)).Paint(Palette.Red);
            var way = UiKit.Box(panel.bars, "Way", new(0.5f, 1), new(0, -10), new(Width, 3));
            way.Paint(Palette.Cream.Alpha(0.5f));
            UiKit.Box(way, "Shore", left, Vector2.zero, new(12, 12)).Paint(Palette.Gold, UiKit.Diamond);
            panel.fish = UiKit.Box(way, "Fish", left, Vector2.zero, new(22, 22));
            panel.fish.pivot = middle;
            panel.fish.Paint(Palette.Kalimaya, UiKit.Disc);
        }

        void Start() => fishing = PlayerController.I.GetComponent<Fishing>();

        void Update()
        {
            var phase = fishing.Phase;
            string click = Loc.T("Klik kiri", "Left click");
            string say = phase switch
            {
                FishingPhase.Wait => Loc.T($"Tunggu sampai kukumbul tenggelam, lalu <b>{click}</b>", $"Wait for the float to go under, then <b>{click}</b>"),
                FishingPhase.Bite => Loc.T($"<b>{click.ToUpperInvariant()}!</b>", $"<b>{click.ToUpperInvariant()}!</b>"),
                FishingPhase.Reel => fishing.Surging ? Loc.T("Ikan melawan, kendurkan!", "It is running, ease off!") : Loc.T("<b>Tahan klik kiri</b> untuk menarik", "<b>Hold left click</b> to pull"),
                _ => "",
            };
            group.alpha = Mathf.MoveTowards(group.alpha, say == "" ? 0 : 1, 6 * Time.unscaledDeltaTime);
            bars.gameObject.SetActive(phase == FishingPhase.Reel);
            // The last words stay while the panel fades.
            if (say == "") return;
            words.text = say;
            words.color = phase == FishingPhase.Bite || fishing.Surging ? Palette.Gold : Palette.Cream;
            box.sizeDelta = new(words.preferredWidth + 240, 56);
            box.localScale = Vector3.one * (phase == FishingPhase.Bite ? 1.25f + 0.08f * Mathf.Sin(Time.time * 22) : 1);
            if (phase != FishingPhase.Reel) return;
            UiKit.SetBar(strain, fishing.Tension);
            strainFill.color = fishing.Tension > 0.8f ? Palette.Red : Color.Lerp(Palette.Hijau, Palette.Gold, fishing.Tension / 0.8f);
            fish.anchoredPosition = new(Mathf.Clamp01(fishing.Away / 1.4f) * Width, 0);
        }
    }
}
