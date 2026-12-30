using UnityEngine.InputSystem;

namespace Rewind.Game
{
    /// <summary>The game's only control: is anything pressed, anywhere?</summary>
    public sealed class HoldInput
    {
        public bool Held { get; private set; }
        public bool PressedThisFrame { get; private set; }

        public void Poll()
        {
            bool held = AnyPress();
            PressedThisFrame = held && !Held;
            Held = held;
        }

        static bool AnyPress()
        {
            var touch = Touchscreen.current;
            if (touch != null)
            {
                var touches = touch.touches;
                for (int i = 0; i < touches.Count; i++)
                    if (touches[i].press.isPressed) return true;
            }
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
            return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
        }
    }
}
