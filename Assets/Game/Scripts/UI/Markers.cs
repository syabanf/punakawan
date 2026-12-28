using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>Labels pinned to things in the world: enemy bars, counter warnings, damage numbers, the objective.</summary>
    public class Markers : MonoBehaviour
    {
        public static Markers I { get; private set; }

        class Tag
        {
            public RectTransform root, bar;
            public Image warning, eye;
            public TextMeshProUGUI key;
        }

        class Popup
        {
            public TextMeshProUGUI text;
            public Vector3 at;
            public float age;
        }

        readonly List<Tag> tags = new();
        readonly List<Popup> popups = new();
        RectTransform layer, objective, hold;
        TextMeshProUGUI distance, far;
        Canvas canvas;
        Camera cam;

        void Awake()
        {
            I = this;
            canvas = UiKit.Canvas("Markers", 4, transform);
            layer = UiKit.Fill(canvas.transform, "Layer");
            objective = Pin("Objective", new Vector2(30, 30));
            objective.Paint(Palette.Gold, UiKit.Diamond);
            UiKit.Box(objective, "Core", Vector2.one / 2, Vector2.zero, new Vector2(12, 12)).Paint(Palette.Ink, UiKit.Diamond);
            var glow = UiKit.Box(objective, "Glow", Vector2.one / 2, Vector2.zero, new Vector2(80, 80));
            glow.Paint(Palette.Gold.Alpha(0.4f), UiKit.Soft);
            distance = UiKit.Box(objective, "Distance", new Vector2(0.5f, 1), new Vector2(0, -32), new Vector2(160, 30))
                .Write("", 20, Palette.Cream, TextAlignmentOptions.Center);
            MakeLock();
        }

        /// <summary>Four arrows that close in on the locked enemy.</summary>
        void MakeLock()
        {
            hold = Pin("Lock", Vector2.one * 100);
            UiKit.Fill(hold, "Ring").Paint(Palette.Gold.Alpha(0.45f), UiKit.Thin);
            for (int i = 0; i < 4; i++)
            {
                var turn = Quaternion.Euler(0, 0, i * 90);
                var tip = UiKit.Box(hold, "Tip", new Vector2(0.5f, 0.5f) + (Vector2)(turn * Vector3.up) * 0.5f, Vector2.zero, new Vector2(20, 20));
                tip.pivot = Vector2.one / 2;
                tip.localRotation = turn * Quaternion.Euler(0, 0, 180);
                tip.Paint(Palette.Gold, UiKit.Arrow);
            }
            far = Pin("Lock distance", new Vector2(160, 30)).Write("", 20, Palette.Gold, TextAlignmentOptions.Center);
        }

        void PlaceLock()
        {
            var foe = Kunci.I.Target;
            bool show = Project(foe?.Core ?? Vector3.zero, out var at) && foe != null;
            hold.gameObject.SetActive(show);
            far.gameObject.SetActive(show && Siege.On);
            if (!show) return;
            float away = Vector3.Distance(foe.Core, cam.transform.position);
            float wide = Mathf.Clamp(foe.Girth * 2.4f / (away * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2)) * layer.rect.height / 2, 56, 420);
            hold.anchoredPosition = at;
            hold.sizeDelta = Vector2.one * Mathf.Lerp(hold.sizeDelta.x, wide, 12 * Time.unscaledDeltaTime);
            hold.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * 35);
            far.rectTransform.anchoredPosition = at - Vector2.up * (hold.sizeDelta.y / 2 + 26);
            far.text = $"{Vector3.Distance(foe.Core, PlayerController.I.transform.position):0} m";
        }

        void Start() => cam = Camera.main;

        RectTransform Pin(string name, Vector2 size)
        {
            var r = UiKit.Box(layer, name, Vector2.zero, Vector2.zero, size);
            r.pivot = Vector2.one / 2;
            return r;
        }

        void LateUpdate()
        {
            bool playing = GameManager.Playing;
            layer.gameObject.SetActive(playing);
            if (!playing) return;
            PlaceObjective();
            PlaceTags();
            PlaceLock();
            MovePopups();
        }

        /// <summary>Screen position in canvas units; false when behind the camera.</summary>
        bool Project(Vector3 world, out Vector2 at)
        {
            var p = cam.WorldToScreenPoint(world);
            at = (Vector2)p / canvas.scaleFactor;
            return p.z > 0;
        }

        void PlaceObjective()
        {
            var target = QuestLine.I.Target;
            var player = PlayerController.I.transform.position;
            // In a fight the marker would sit on top of the enemy.
            bool show = target.HasValue && !(EnemyDirector.I.InCombat && Vector3.Distance(target.Value, player) < 9)
                && !(Kunci.I.Target is { } held && Vector3.Distance(target.Value, held.Core) < 6);
            objective.gameObject.SetActive(show);
            if (!show) return;
            var size = layer.rect.size;
            bool front = Project(target.Value, out var at);
            // Behind the camera the projection flips; mirror it and hold it at the lower edge.
            if (!front) at = new Vector2(size.x - at.x, 0);
            objective.anchoredPosition = new Vector2(Mathf.Clamp(at.x, 80, size.x - 80), Mathf.Clamp(at.y, 400, size.y - 90));
            distance.text = $"{Vector3.Distance(target.Value, player):0} m";
        }

        void PlaceTags()
        {
            var player = PlayerController.I;
            bool vision = player.GetComponent<PlayerCombat>().VisionLeft > 0;
            int used = 0;
            foreach (var e in EnemyDirector.I.Alive())
            {
                float d = Vector3.Distance(e.transform.position, player.transform.position);
                bool show = e.Kind != EnemyKind.Boss && (e.Health < e.MaxHealth || e.Aware || e.Suspicion > 0) || e.Threatening || e.Deadly || vision;
                if (!show || d > (vision ? 60 : 30) || !Project(e.transform.position + Vector3.up * (2.15f * e.transform.localScale.y), out var at)) continue;
                if (used == tags.Count) tags.Add(NewTag());
                var tag = tags[used++];
                tag.root.gameObject.SetActive(true);
                tag.root.anchoredPosition = at;
                tag.bar.parent.gameObject.SetActive(e.Kind != EnemyKind.Boss && (e.Aware || e.Health < e.MaxHealth));
                UiKit.SetBar(tag.bar, e.Share);
                tag.warning.gameObject.SetActive(e.Threatening || e.Deadly);
                tag.warning.color = tag.key.color = e.Deadly ? Palette.Red : Palette.Gold;
                tag.key.text = e.Deadly ? "E" : "Q";
                tag.warning.rectTransform.localScale = Vector3.one * (1 + 0.25f * Mathf.Sin(Time.time * 22));
                tag.eye.gameObject.SetActive(!e.Aware && e.Suspicion > 0);
                tag.eye.color = Color.Lerp(Palette.Cream, Palette.Red, e.Suspicion);
                tag.eye.fillAmount = e.Suspicion;
            }
            for (int i = used; i < tags.Count; i++) tags[i].root.gameObject.SetActive(false);
        }

        Tag NewTag()
        {
            var middle = Vector2.one / 2;
            var tag = new Tag { root = Pin("Enemy", new Vector2(96, 10)) };
            tag.bar = UiKit.Bar(tag.root, "Health", middle, Vector2.zero, new Vector2(96, 11), Palette.Red);
            tag.warning = UiKit.Box(tag.root, "Counter now", middle, new Vector2(0, 34), new Vector2(44, 44)).Paint(Palette.Gold, UiKit.Ring);
            tag.key = UiKit.Fill(tag.warning.transform, "Key").Write("Q", 24, Palette.Gold, TextAlignmentOptions.Center, true);
            tag.eye = UiKit.Box(tag.root, "Suspicion", middle, new Vector2(0, 26), new Vector2(34, 34)).Paint(Palette.Cream, UiKit.Ring);
            tag.eye.type = Image.Type.Filled;
            tag.eye.fillMethod = Image.FillMethod.Radial360;
            return tag;
        }

        public void Number(Vector3 at, float amount, bool critical)
        {
            var p = popups.Find(x => !x.text.gameObject.activeSelf);
            if (p == null)
            {
                p = new Popup { text = Pin("Number", new Vector2(200, 60)).Write("", 30, Palette.Cream, TextAlignmentOptions.Center, true) };
                popups.Add(p);
            }
            p.text.gameObject.SetActive(true);
            p.text.text = Mathf.RoundToInt(amount).ToString();
            p.text.color = critical ? Palette.Gold : Palette.Cream;
            p.text.fontSize = critical ? 46 : 30;
            p.at = at + Random.insideUnitSphere * 0.35f;
            p.age = 0;
        }

        void MovePopups()
        {
            foreach (var p in popups)
            {
                if (!p.text.gameObject.activeSelf) continue;
                p.age += Time.deltaTime;
                bool front = Project(p.at + Vector3.up * (0.9f * Ease.OutCubic(Mathf.Min(1, p.age / 0.7f))), out var at);
                p.text.rectTransform.anchoredPosition = at;
                p.text.alpha = Mathf.Clamp01((0.75f - p.age) * 4);
                if (!front || p.age > 0.75f) p.text.gameObject.SetActive(false);
            }
        }
    }
}
