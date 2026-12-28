using System.Collections;
using TMPro;
using UnityEngine;

namespace Akik
{
    /// <summary>Speaker name and typed-out text at the bottom of the screen.</summary>
    public class DialogueBox : MonoBehaviour
    {
        public static DialogueBox I { get; private set; }

        const float LettersPerSecond = 55;

        /// <summary>Id of whoever is talking now.</summary>
        public string Speaker { get; private set; } = "";
        public bool Open => box && box.gameObject.activeSelf;

        RectTransform box;
        TextMeshProUGUI who, text, hint;

        void Awake() => I = this;

        void Start()
        {
            var canvas = UiKit.Canvas("Dialogue", 20, transform);
            box = UiKit.Box(canvas.transform, "Box", new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(1240, 220));
            box.Paint(Color.white, UiKit.Panel);
            var plate = UiKit.Box(box, "Name plate", new Vector2(0, 1), new Vector2(40, 28), new Vector2(380, 56));
            plate.Paint(Palette.Maroon, UiKit.Plate);
            UiKit.Fill(plate, "Edge").Paint(Palette.Gold, UiKit.PlateEdge);
            var top = new Vector2(0, 1);
            who = UiKit.Fill(plate, "Who").Write("", 28, Palette.Cream, TextAlignmentOptions.Center, true);
            text = UiKit.Box(box, "Text", top, new Vector2(56, -48), new Vector2(1128, 116)).Write("", 30, Palette.Cream, TextAlignmentOptions.TopLeft);
            hint = UiKit.Box(box, "Hint", new Vector2(1, 0), new Vector2(-44, 22), new Vector2(300, 28)).Write("", 20, Palette.Cream.Alpha(0.6f), TextAlignmentOptions.Right);
            box.gameObject.SetActive(false);
        }

        public IEnumerator Show(string speaker, Line[] lines)
        {
            Speaker = speaker;
            box.gameObject.SetActive(true);
            hint.text = Loc.T("Spasi: lanjut", "Space: continue");
            yield return null;
            foreach (var line in lines)
            {
                Speaker = line.who;
                who.text = Story.NameOf(line.who);
                text.text = line.text;
                text.maxVisibleCharacters = 0;
                float shown = 0;
                while (shown < text.text.Length && !GameInput.Down(Act.Submit))
                {
                    shown += LettersPerSecond * Time.unscaledDeltaTime;
                    text.maxVisibleCharacters = (int)shown;
                    yield return null;
                }
                text.maxVisibleCharacters = int.MaxValue;
                yield return null;
                while (!GameInput.Down(Act.Submit)) yield return null;
                Audio.Play(Sfx.Click, 0.4f);
                yield return null;
            }
            box.gameObject.SetActive(false);
            Speaker = "";
        }
    }
}
