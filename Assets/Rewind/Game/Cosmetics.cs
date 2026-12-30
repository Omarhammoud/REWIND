using System;
using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    public enum CosmeticSlot { Orb, Trail, Sparks, World }

    /// <summary>Changes only how the game looks. Style picks the drawing variant, or the theme for World.</summary>
    [Serializable]
    public struct Cosmetic
    {
        public string Id, Name;
        public CosmeticSlot Slot;
        public int Price, Style;

        public Cosmetic(CosmeticSlot slot, string id, string name, int price, int style)
        {
            Slot = slot; Id = id; Name = name; Price = price; Style = style;
        }
    }

    [Serializable]
    public struct Zone
    {
        public Color Bottom, Top;
        public Zone(float r0, float g0, float b0, float r1, float g1, float b1)
        {
            Bottom = new Color(r0, g0, b0); Top = new Color(r1, g1, b1);
        }
    }

    /// <summary>World colours. Hazard red is deliberately not part of a theme: danger always looks the same.</summary>
    [Serializable]
    public class Theme
    {
        public string Name;
        public Color ForwardOrb, RewindOrb;
        public Zone Rewind;
        public Zone[] Zones;

        /// <summary>Backdrop colours at a distance, blending over the last quarter of each zone.</summary>
        public Zone ZoneAt(float distance, float length)
        {
            float z = Mathf.Max(distance, 0f) / length;
            Zone a = Zones[(int)z % Zones.Length], b = Zones[((int)z + 1) % Zones.Length];
            float t = Mathf.SmoothStep(0f, 1f, (z - (int)z - 0.75f) * 4f);
            return new Zone { Bottom = Color.Lerp(a.Bottom, b.Bottom, t), Top = Color.Lerp(a.Top, b.Top, t) };
        }
    }

    /// <summary>What the player currently looks like: equipped items, or one being tried on in the menu.</summary>
    public sealed class PlayerLook
    {
        static readonly int SlotCount = Enum.GetValues(typeof(CosmeticSlot)).Length;
        readonly GameConfig _config;
        readonly int[] _styles = new int[SlotCount];

        public PlayerLook(GameConfig config)
        {
            _config = config;
            Refresh();
        }

        public int Orb => _styles[(int)CosmeticSlot.Orb];
        public int Trail => _styles[(int)CosmeticSlot.Trail];
        public int Sparks => _styles[(int)CosmeticSlot.Sparks];
        public Theme Theme => _config.Themes[Mathf.Clamp(_styles[(int)CosmeticSlot.World], 0, _config.Themes.Length - 1)];

        public void Refresh()
        {
            Array.Clear(_styles, 0, SlotCount);
            foreach (Cosmetic c in _config.Cosmetics)
                if (SaveSystem.Profile.EquippedIn((int)c.Slot) == c.Id) _styles[(int)c.Slot] = c.Style;
        }

        public void TryOn(in Cosmetic c) => _styles[(int)c.Slot] = c.Style;
    }
}
