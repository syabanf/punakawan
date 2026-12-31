using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Scripting;

namespace Akik
{
    /// <summary>
    /// Bare hands as the controller of Mode Arcade. The page watches the camera and sends a stick, an aim and buttons, which show
    /// up here as a gamepad. The lock finds the enemies, so the aiming hand only has to choose between them.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class Tangan : MonoBehaviour
    {
        public enum Link { Off, Asking, Steady, Ready, Failed }

        public static Tangan I { get; private set; }
        /// <summary>Degrees the right hand turns the camera this frame, while nothing is locked.</summary>
        public static Vector2 Look { get; private set; }
        /// <summary>-1 or 1 on the frame the right hand asks for the enemy on that side.</summary>
        public static int Flick { get; private set; }
        /// <summary>Petruk is flown by hand.</summary>
        public static bool Flying => I.State == Link.Ready && Siege.On;

        public Link State { get; private set; }
        /// <summary>Why it failed: "denied", "camera" or "detector".</summary>
        public string Problem { get; private set; }
        public event Action Changed;

        /// <summary>Where the picture of the player goes: a menu page comes before the corner of the sky mode.</summary>
        public RectTransform Page { get; set; }
        public RectTransform Corner { get; set; }

        Gamepad pad;
        Vector2 aim;
        Vector3 shown;
        GameState lastState;
        bool centred, released;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void HandsOpen();
        [DllImport("__Internal")] static extern void HandsClose();
        [DllImport("__Internal")] static extern void HandsCalibrate();
        [DllImport("__Internal")] static extern void HandsShow(float x, float y, float width, bool english);
#else
        static void HandsOpen() => I.Receive("failed camera");
        static void HandsClose() { }
        static void HandsCalibrate() { }
        static void HandsShow(float x, float y, float width, bool english) { }
#endif

        /// <summary>It outlives the scene, so another round needs no new calibration.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            I = new GameObject("Tangan").AddComponent<Tangan>();
            DontDestroyOnLoad(I.gameObject);
        }

        public void Open()
        {
            Become(Link.Asking);
            HandsOpen();
        }

        public void Calibrate() => HandsCalibrate();

        public void Close()
        {
            HandsClose();
            LetGo(Link.Off);
        }

        void Become(Link next)
        {
            State = next;
            shown = -Vector3.one;
            Changed?.Invoke();
        }

        void LetGo(Link next)
        {
            if (pad != null) InputSystem.RemoveDevice(pad);
            pad = null;
            aim = Vector2.zero;
            if (Flying && GameManager.Playing) GameManager.I.Set(GameState.Paused);
            Become(next);
        }

        /// <summary>Called by the web page.</summary>
        [Preserve]
        public void Receive(string message)
        {
            var words = message.Split(' ');
            switch (words[0])
            {
                case "steady":
                    LetGo(Link.Steady);
                    break;
                case "ready":
                    pad = InputSystem.AddDevice<Gamepad>("Hands");
                    released = false;
                    Audio.Play(Sfx.Sync, 0.5f);
                    Become(Link.Ready);
                    break;
                case "failed":
                    Problem = words[1];
                    LetGo(Link.Failed);
                    break;
                case "hands":
                    if (pad != null) Press(words);
                    break;
            }
        }

        /// <summary>"hands", the stick, the button mask and the aim. In a menu the left hand moves and the right fist chooses.</summary>
        void Press(string[] words)
        {
            uint mask = (uint)Remot.Number(words[3]);
            if (lastState != GameManager.I.State) released = false;
            lastState = GameManager.I.State;
            // A fist that was still firing when a menu opened chooses nothing there.
            released |= mask == 0;
            bool sky = GameManager.Playing && Siege.On, menu = Cursor.visible;
            var stick = sky || menu ? new Vector2(Remot.Number(words[1]), Remot.Number(words[2])) : Vector2.zero;
            if (menu) mask = (mask & 1u << (int)GamepadButton.West) != 0 ? 1u << (int)GamepadButton.South : 0;
            if (!released || !(sky || menu)) mask = 0;
            aim = sky ? new Vector2(Remot.Number(words[4]), Remot.Number(words[5])) : Vector2.zero;
            InputSystem.QueueStateEvent(pad, Remot.Pad(stick, mask));
        }

        void Update()
        {
            Steer();
            Show();
        }

        void Steer()
        {
            (Look, Flick) = (Vector2.zero, 0);
            if (!Flying || !GameManager.Playing) return;
            if (Mathf.Abs(aim.x) < 0.3f) centred = true;
            if (Kunci.I.Target != null)
            {
                if (!centred || Mathf.Abs(aim.x) < 0.7f) return;
                Flick = (int)Mathf.Sign(aim.x);
                centred = false;
                return;
            }
            if (aim != Vector2.zero)
            {
                Look = aim * (100 * Time.deltaTime);
                return;
            }
            // A resting hand lets the camera find the next ring or the enemy behind him.
            if (Siege.I.Target is not { } goal) return;
            var way = goal - (PlayerController.I.transform.position + Vector3.up);
            var turn = new Vector2(
                Mathf.DeltaAngle(CameraRig.I.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg),
                CameraRig.I.Pitch + Mathf.Asin(way.normalized.y) * Mathf.Rad2Deg);
            Look = Vector2.ClampMagnitude(turn * 2.5f, 100) * Time.deltaTime;
        }

        /// <summary>Tells the page where to draw the player, whenever that place moves.</summary>
        void Show()
        {
            if (State is not (Link.Steady or Link.Ready)) return;
            var frame = Page ? Page : Corner && Corner.gameObject.activeInHierarchy ? Corner : null;
            var place = Vector3.zero;
            if (frame)
            {
                var corners = new Vector3[4];
                frame.GetWorldCorners(corners);
                place = new Vector3(corners[1].x / Screen.width, 1 - corners[1].y / Screen.height, (corners[2].x - corners[1].x) / Screen.width);
            }
            if (place == shown) return;
            shown = place;
            HandsShow(place.x, place.y, place.z, Loc.English);
        }
    }
}
