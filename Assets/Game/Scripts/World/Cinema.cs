using System;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;

namespace Akik
{
    /// <summary>One camera move: where the lens travels, what it looks at, and the words shown meanwhile.</summary>
    public struct Shot
    {
        public Vector3 from, to, look, lookTo;
        public float seconds, fov;
        public Text2 title, sub;
    }

    /// <summary>Plays camera moves between black bars. Any confirm key skips them.</summary>
    public class Cinema : MonoBehaviour
    {
        public static Cinema I { get; private set; }

        CinemachineCamera lens;
        CinemachineBrain brain;
        RectTransform top, bottom;
        CanvasGroup words, hint;
        TextMeshProUGUI title, sub, skip;
        float open, shown;

        void Awake()
        {
            I = this;
            lens = new GameObject("Cinema camera").AddComponent<CinemachineCamera>();
            lens.Priority = 100;
            lens.gameObject.SetActive(false);

            var canvas = UiKit.Canvas("Cinema", 40, transform).transform;
            top = Bar(canvas, 1);
            bottom = Bar(canvas, 0);
            var box = UiKit.Box(canvas, "Words", new(0.5f, 0), new(0, 190), new(1500, 170));
            words = box.gameObject.AddComponent<CanvasGroup>();
            title = UiKit.Box(box, "Title", new(0.5f, 1), Vector2.zero, new(1500, 100)).Write("", 74, Palette.Cream, TextAlignmentOptions.Center, true);
            title.characterSpacing = 10;
            sub = UiKit.Box(box, "Sub", new(0.5f, 0), Vector2.zero, new(1500, 56)).Write("", 32, Palette.Gold, TextAlignmentOptions.Center);
            var corner = UiKit.Box(canvas, "Skip", new(1, 0), new(-56, 44), new(400, 40));
            hint = corner.gameObject.AddComponent<CanvasGroup>();
            skip = corner.Write("", 22, Palette.Cream.Alpha(0.7f), TextAlignmentOptions.Right);
            words.alpha = hint.alpha = 0;
        }

        void Start() => brain = Camera.main.GetComponent<CinemachineBrain>();

        static RectTransform Bar(Transform canvas, float edge)
        {
            var bar = UiKit.Box(canvas, "Bar", new(0.5f, edge), Vector2.zero, new(4000, 0));
            bar.pivot = new(0.5f, edge);
            bar.Paint(Color.black);
            return bar;
        }

        /// <summary>Black bars, 0 for none and 1 for a wide picture.</summary>
        public void Bars(float share) => open = share;

        void Update()
        {
            shown = Mathf.MoveTowards(shown, open, 2.2f * Time.unscaledDeltaTime);
            top.sizeDelta = bottom.sizeDelta = new(4000, 128 * Ease.InOut(shown));
        }

        /// <summary>Runs the shots, then hands the picture back to the game's own camera.</summary>
        public IEnumerator Play(params Shot[] shots)
        {
            GameManager.I.Set(GameState.Cutscene);
            Bars(1);
            skip.text = Loc.T("Spasi  lewati", "Space  skip");
            hint.alpha = 1;
            brain.DefaultBlend.Style = CinemachineBlendDefinition.Styles.Cut;
            lens.gameObject.SetActive(true);
            bool skipped = false;
            for (int i = 0; i < shots.Length && !skipped; i++)
            {
                var shot = shots[i];
                title.text = shot.title;
                sub.text = shot.sub;
                lens.Lens.FieldOfView = shot.fov > 0 ? shot.fov : 50;
                for (float t = 0; t < 1 && !skipped; t += Time.deltaTime / shot.seconds)
                {
                    Pose(shot, t);
                    words.alpha = Mathf.Clamp01(Mathf.Min(t * shot.seconds - 0.4f, (1 - t) * shot.seconds) * 1.6f);
                    yield return null;
                    skipped = GameInput.Down(Act.Submit);
                }
            }
            words.alpha = hint.alpha = 0;
            brain.DefaultBlend.Style = skipped ? CinemachineBlendDefinition.Styles.Cut : CinemachineBlendDefinition.Styles.EaseInOut;
            brain.DefaultBlend.Time = 1.6f;
            lens.gameObject.SetActive(false);
            Bars(0);
        }

        void Pose(Shot shot, float t)
        {
            // Slow at both ends, steady in between.
            t = Mathf.Lerp(t, Ease.InOut(t), 0.55f);
            var at = Vector3.Lerp(shot.from, shot.to, t);
            lens.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Lerp(shot.look, shot.lookTo == default ? shot.look : shot.lookTo, t) - at));
        }
    }
}
