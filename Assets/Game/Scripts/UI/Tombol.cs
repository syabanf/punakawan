using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>A menu button. The one under the mouse or the gamepad fills with gold between two stones.</summary>
    public class Tombol : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        Button button;
        Image plate, edge;
        Image[] stones;
        TMP_Text label;
        Color rest;
        bool chosen;
        float glow;
        int born;

        public void Dress(Button owner, Image fill, Image outline, Image[] ends, TMP_Text words, Color quiet)
        {
            (button, plate, edge, stones, label, rest, born) = (owner, fill, outline, ends, words, quiet, Time.frameCount);
            Show();
        }

        public void OnPointerEnter(PointerEventData _)
        {
            if (button.interactable) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnSelect(BaseEventData _)
        {
            chosen = true;
            // A page that was rebuilt picks its button at once, without the fade.
            if (Time.frameCount == born) glow = 1;
            else Audio.Play(Sfx.Click, 0.2f);
        }

        public void OnDeselect(BaseEventData _) => chosen = false;

        void Update()
        {
            glow = Mathf.MoveTowards(glow, chosen ? 1 : 0, 7 * Time.unscaledDeltaTime);
            Show();
        }

        void Show()
        {
            float strength = button.interactable ? 1 : 0.4f, lit = Mathf.SmoothStep(0, 1, glow);
            var gold = Color.Lerp(Palette.Gold, Color.white, 0.12f + 0.08f * Mathf.Sin(Time.unscaledTime * 4));
            plate.color = Color.Lerp(rest, gold, lit).Alpha(Mathf.Lerp(rest.a, 1, lit) * strength);
            edge.color = Palette.Gold.Alpha(Mathf.Lerp(0.55f, 1, lit) * strength);
            label.color = Color.Lerp(Palette.Cream, Color.black, lit).Alpha(strength);
            label.fontStyle = lit > 0.5f ? FontStyles.Bold : FontStyles.Normal;
            foreach (var stone in stones)
            {
                stone.color = Palette.Gold.Alpha(lit);
                stone.rectTransform.localScale = Vector3.one * lit;
            }
        }
    }
}
