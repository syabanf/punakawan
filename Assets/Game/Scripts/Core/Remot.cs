using System;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Scripting;

namespace Akik
{
    /// <summary>
    /// A phone as the controller of the web build. The page hands out a code, the phone enters it on kontroler.html, and
    /// from then on it shows up here as a gamepad with a touch pad for the camera.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class Remot : MonoBehaviour
    {
        public enum Link { Off, Asking, Waiting, Paired, Failed }

        public static Remot I { get; private set; }
        /// <summary>Degrees the finger on the phone turned the camera this frame.</summary>
        public static Vector2 Look { get; private set; }

        public Link State { get; private set; }
        public string Code { get; private set; }
        public string Address { get; private set; }
        public event Action Changed;

        /// <summary>Bits of the phone's button mask above the buttons of a gamepad.</summary>
        const int LeftTrigger = 14, RightTrigger = 15;

        Gamepad pad;
        Vector2 turned;
        string told;
        float health;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void RemotOpen();
        [DllImport("__Internal")] static extern void RemotSend(string text);
#else
        static void RemotOpen() => I.Receive("lost");
        static void RemotSend(string text) { }
#endif

        /// <summary>It outlives the scene, so going back to the title keeps the phone.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            I = new GameObject("Remot").AddComponent<Remot>();
            DontDestroyOnLoad(I.gameObject);
        }

        /// <summary>Asks the page for a code, unless there is one.</summary>
        public void Open()
        {
            if (State is not (Link.Off or Link.Failed)) return;
            Become(Link.Asking);
            RemotOpen();
        }

        void Become(Link next)
        {
            State = next;
            Changed?.Invoke();
        }

        /// <summary>Called by the web page with every message of the link.</summary>
        [Preserve]
        public void Receive(string message)
        {
            var words = message.Split(' ');
            switch (words[0])
            {
                case "code":
                    (Code, Address) = (words[1], words[2]);
                    Become(Link.Waiting);
                    break;
                case "in":
                    pad ??= InputSystem.AddDevice<Gamepad>("Phone");
                    // The player looks at the phone, so the page need not have the keyboard.
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    told = null;
                    Audio.Play(Sfx.Sync, 0.5f);
                    Become(Link.Paired);
                    break;
                case "out":
                    LetGo(Link.Waiting);
                    break;
                case "lost":
                    LetGo(Link.Failed);
                    break;
                case "pad":
                    Press(words);
                    break;
            }
        }

        void LetGo(Link next)
        {
            if (pad != null)
            {
                InputSystem.RemoveDevice(pad);
                pad = null;
                if (GameManager.Playing) GameManager.I.Set(GameState.Paused);
            }
            Become(next);
        }

        /// <summary>"pad", the stick, the button mask, and how far the camera finger moved.</summary>
        void Press(string[] words)
        {
            if (pad == null || words.Length != 6) return;
            InputSystem.QueueStateEvent(pad, Pad(new Vector2(Number(words[1]), Number(words[2])), (uint)Number(words[3])));
            turned += new Vector2(Number(words[4]), Number(words[5]));
        }

        public static float Number(string word) => float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && float.IsFinite(n) ? n : 0;

        /// <summary>A gamepad with this left stick and these buttons, as the web page numbers them.</summary>
        public static GamepadState Pad(Vector2 stick, uint mask) => new()
        {
            leftStick = Vector2.ClampMagnitude(stick, 1),
            buttons = mask & (1u << LeftTrigger) - 1,
            leftTrigger = mask >> LeftTrigger & 1,
            rightTrigger = mask >> RightTrigger & 1,
        };

        void Update()
        {
            (Look, turned) = (turned, Vector2.zero);
            if (State != Link.Paired) return;
            if (PlayerStats.I.Health < health) RemotSend("shake");
            health = PlayerStats.I.Health;
            var mode = GameManager.I.State switch
            {
                GameState.Playing => Siege.On ? "sky" : "ground",
                GameState.Dialogue or GameState.Cutscene => "story",
                _ => "menu",
            };
            var news = $"{mode} {(Loc.English ? "en" : "id")}";
            if (news == told) return;
            told = news;
            RemotSend(news);
        }
    }
}
