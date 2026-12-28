using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>The strip at the top that turns with the camera and carries the objective.</summary>
    public class Compass : MonoBehaviour
    {
        /// <summary>Half of the strip in units, and in degrees.</summary>
        const float Half = 330, Sweep = 75;

        readonly TextMeshProUGUI[] points = new TextMeshProUGUI[8];
        readonly Image[] ticks = new Image[24];
        Image goal;
        TextMeshProUGUI weather;
        Transform view;

        public static void Build(RectTransform root)
        {
            var top = new Vector2(0.5f, 1);
            var strip = UiKit.Box(root, "Compass", top, new(0, -26), new(Half * 2, 44));
            UiKit.Fill(strip, "Ribbon").Paint(Palette.Ink.Alpha(0.75f), UiKit.Band);
            UiKit.Box(strip, "Rim", new(0.5f, 0), Vector2.zero, new(Half * 2, 2)).Paint(Palette.Gold, UiKit.Band);
            UiKit.Box(strip, "Needle", new(0.5f, 0), new(0, -9), new(16, 16)).Paint(Palette.Gold, UiKit.Arrow);
            strip.gameObject.AddComponent<Compass>().Fill(strip);
        }

        void Fill(RectTransform strip)
        {
            view = Camera.main.transform;
            var middle = Vector2.one / 2;
            for (int i = 0; i < ticks.Length; i++)
                ticks[i] = UiKit.Box(strip, "Tick", middle, Vector2.zero, new(2, 8)).Paint(Palette.Cream);
            for (int i = 0; i < points.Length; i++)
                points[i] = UiKit.Box(strip, "Point", middle, Vector2.zero, new(60, 34)).Write("", i % 2 == 0 ? 25 : 16, Palette.Cream, TextAlignmentOptions.Center, true);
            weather = UiKit.Box(strip, "Weather", middle, new(0, -36), new(420, 26)).Write("", 16, Palette.Kalimaya, TextAlignmentOptions.Center);
            goal = UiKit.Box(strip, "Goal", middle, Vector2.zero, new(24, 24)).Paint(Palette.Gold, UiKit.Diamond);
            UiKit.Box(goal.transform, "Core", middle, Vector2.zero, new(10, 10)).Paint(Palette.Ink, UiKit.Diamond);
        }

        void LateUpdate()
        {
            float heading = view.eulerAngles.y;
            string[] names = Loc.English ? new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" } : new[] { "U", "TL", "T", "TG", "S", "BD", "B", "BL" };
            for (int i = 0; i < ticks.Length; i++)
                Place(ticks[i], Mathf.DeltaAngle(heading, i * 15), i % 3 == 0 ? 0 : 0.45f);
            for (int i = 0; i < points.Length; i++)
            {
                points[i].text = names[i];
                Place(points[i], Mathf.DeltaAngle(heading, i * 45), i % 2 == 0 ? 1 : 0.7f);
            }
            weather.text = Cuaca.I.Now == Langit.Cerah ? "" : Cuaca.Name(Cuaca.I.Now);
            var target = QuestLine.I.Target;
            goal.gameObject.SetActive(target.HasValue);
            if (!target.HasValue) return;
            var way = target.Value - PlayerController.I.transform.position;
            float angle = Mathf.DeltaAngle(heading, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
            goal.rectTransform.anchoredPosition = new(Mathf.Clamp(angle / Sweep, -1, 1) * Half, 0);
        }

        /// <summary>Marks fade towards the ends of the strip.</summary>
        static void Place(Graphic mark, float angle, float strength)
        {
            float share = angle / Sweep;
            mark.rectTransform.anchoredPosition = new(share * Half, 0);
            mark.color = Palette.Cream.Alpha(strength * Mathf.Clamp01((1 - Mathf.Abs(share)) * 3));
        }
    }
}
