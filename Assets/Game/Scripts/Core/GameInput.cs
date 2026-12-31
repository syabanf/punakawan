using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Akik
{
    public enum Act { Jump, Attack, Heavy, Counter, Dodge, Crouch, Interact, Power, Vision, Heal, Whistle, Upgrade, Wardrobe, Lock, Pause, Submit, Language }

    /// <summary>Keyboard, mouse, gamepad, phone and bare hands in one place. Tests drive the game through the Virtual fields.</summary>
    public static class GameInput
    {
        public static bool Virtual;
        public static Vector2 VirtualMove;
        public static bool VirtualSprint, VirtualAim, VirtualHold;
        public static float VirtualRise;
        public static readonly HashSet<Act> VirtualPresses = new();

        public static Vector2 Move
        {
            get
            {
                if (Virtual) return VirtualMove;
                var v = Vector2.zero;
                var k = Keyboard.current;
                if (k != null)
                {
                    v.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                    v.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                }
                if (Gamepad.current != null) v += Gamepad.current.leftStick.ReadValue();
                return Vector2.ClampMagnitude(v, 1);
            }
        }

        public static Vector2 Look
        {
            get
            {
                if (Virtual) return Vector2.zero;
                var v = Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.11f : Vector2.zero;
                if (Gamepad.current != null) v += Gamepad.current.rightStick.ReadValue() * (170 * Time.unscaledDeltaTime);
                return v + Remot.Look + Tangan.Look;
            }
        }

        /// <summary>-1 or 1 on the frame the wheel turns.</summary>
        public static int Scroll => Virtual || Mouse.current == null ? 0 : -System.Math.Sign(Mouse.current.scroll.ReadValue().y);

        /// <summary>1 climbs and -1 sinks while flying.</summary>
        public static float Rise => Virtual ? VirtualRise
            : (Held(Keyboard.current?.spaceKey) || Held(Gamepad.current?.buttonSouth) ? 1 : 0) - (Held(Keyboard.current?.cKey) || Held(Gamepad.current?.leftTrigger) ? 1 : 0);

        public static bool Sprint => Virtual ? VirtualSprint
            : Held(Keyboard.current?.leftShiftKey) || Held(Gamepad.current?.rightTrigger);

        /// <summary>The right mouse button is a heavy blow when tapped and the bow when held.</summary>
        public static bool Aim => Virtual ? VirtualAim
            : Held(Mouse.current?.rightButton) && Time.unscaledTime - RightPressed > TapSeconds || Held(Gamepad.current?.leftTrigger);

        /// <summary>The attack button is still down, which charges a blow.</summary>
        public static bool AttackHeld => Virtual ? VirtualHold : Held(Mouse.current?.leftButton) || Held(Gamepad.current?.buttonWest);

        const float TapSeconds = 0.18f;
        static float rightPressed;
        static float RightPressed
        {
            get
            {
                if (Hit(Mouse.current?.rightButton)) rightPressed = Time.unscaledTime;
                return rightPressed;
            }
        }

        static bool Tapped(ButtonControl b) => b != null && b.wasReleasedThisFrame && Time.unscaledTime - RightPressed <= TapSeconds;

        public static bool Down(Act act)
        {
            if (Virtual) return VirtualPresses.Remove(act);
            var k = Keyboard.current;
            var m = Mouse.current;
            var g = Gamepad.current;
            return act switch
            {
                Act.Jump => Hit(k?.spaceKey) || Hit(g?.buttonSouth),
                Act.Attack => Hit(m?.leftButton) || Hit(g?.buttonWest),
                Act.Heavy => (Siege.On ? Hit(m?.rightButton) : Tapped(m?.rightButton)) || Hit(g?.buttonNorth),
                Act.Counter => Hit(k?.qKey) || Hit(g?.leftShoulder),
                Act.Dodge => Hit(k?.eKey) || Hit(g?.buttonEast),
                Act.Crouch => Hit(k?.cKey) || Hit(g?.leftStickButton),
                Act.Interact => Hit(k?.fKey) || Hit(g?.dpad.up),
                Act.Power => Hit(k?.rKey) || Hit(g?.rightShoulder),
                Act.Vision => Hit(k?.vKey) || Hit(g?.selectButton),
                Act.Heal => Hit(k?.hKey) || Hit(g?.dpad.down),
                Act.Whistle => Hit(k?.gKey) || Hit(g?.dpad.up),
                Act.Upgrade => Hit(k?.tabKey),
                Act.Wardrobe => Hit(k?.bKey),
                Act.Lock => Hit(k?.tKey) || Hit(m?.middleButton) || Hit(g?.rightStickButton),
                Act.Pause => Hit(k?.escapeKey) || Hit(g?.startButton),
                Act.Submit => Hit(k?.spaceKey) || Hit(k?.enterKey) || Hit(k?.fKey) || Hit(m?.leftButton) || Hit(g?.buttonSouth),
                Act.Language => Hit(k?.lKey) || Hit(g?.buttonNorth),
                _ => false,
            };
        }

        /// <summary>0..3 for a weapon picked this frame, -1 for none. Gamepad cycles from the current one.</summary>
        public static int WeaponSlot(int current)
        {
            if (Virtual) return -1;
            var k = Keyboard.current;
            if (Hit(k?.digit1Key)) return 0;
            if (Hit(k?.digit2Key)) return 1;
            if (Hit(k?.digit3Key)) return 2;
            if (Hit(k?.digit4Key)) return 3;
            if (Hit(Gamepad.current?.dpad.right)) return (current + 1) % 4;
            if (Hit(Gamepad.current?.dpad.left)) return (current + 3) % 4;
            return -1;
        }

        static bool Hit(ButtonControl b) => b != null && b.wasPressedThisFrame;
        static bool Held(ButtonControl b) => b != null && b.isPressed;
    }
}
