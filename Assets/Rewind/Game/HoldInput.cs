using UnityEngine;
using UnityEngine.InputSystem;

namespace Rewind.Game
{
    /// <summary>The game's only control: is anything pressed, anywhere?</summary>
    public sealed class HoldInput
    {
        public bool Held { get; private set; }
        public bool PressedThisFrame { get; private set; }
        /// <summary>Where the press is, in pixels. Null for a key.</summary>
        public Vector2? Position { get; private set; }

        public void Poll()
        {
            bool held = AnyPress(out Vector2? position);
            PressedThisFrame = held && !Held;
            Held = held;
            Position = position;
        }

        static bool AnyPress(out Vector2? position)
        {
            position = null;
            var touch = Touchscreen.current;
            if (touch != null)
            {
                var touches = touch.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (!touches[i].press.isPressed) continue;
                    position = touches[i].position.ReadValue();
                    return true;
                }
            }
            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                position = Mouse.current.position.ReadValue();
                return true;
            }
            return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
        }
    }
}
