using System.Collections.Generic;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// The game's own lettering: single-stroke glyphs on a grid 4 wide and 6 high. Each glyph is a
    /// set of lines written as digit pairs (x then y); a space lifts the pen.
    /// </summary>
    public static class StrokeFont
    {
        public const float Height = 1.5f; // of a glyph one unit wide
        public const float Gap = 0.42f;
        const float NarrowWidth = 0.3f;

        static readonly Dictionary<char, string> Source = new Dictionary<char, string>
        {
            { 'A', "0004264440 0242" }, { 'B', "0006364534230300 23334241300" + "0" }, { 'C', "46060040" }, { 'D', "00062644422000" },
            { 'E', "46060040 0333" }, { 'F', "460600 0333" }, { 'G', "460600404323" }, { 'H', "0006 4046 0343" }, { 'I', "2620" },
            { 'J', "46400002" }, { 'K', "0006 460340" }, { 'L', "060040" }, { 'M', "0006234640" }, { 'N', "00064046" },
            { 'O', "0006464000" }, { 'P', "0006464303" }, { 'Q', "0006464000 2240" }, { 'R', "0006464303 1340" },
            { 'S', "460603434000" }, { 'T', "0646 2620" }, { 'U', "06004046" }, { 'V', "062046" }, { 'W', "0610243046" },
            { 'X', "0640 0046" }, { 'Y', "062346 2320" }, { 'Z', "06460040" },
            { '0', "0006464000" }, { '1', "152620" }, { '2', "0646430040" }, { '3', "06464000 1343" }, { '4', "060242 3430" },
            { '5', "460604444000" }, { '6', "460600404303" }, { '7', "064610" }, { '8', "0006464000 0343" }, { '9', "430306464000" },
            { '+', "0343 2125" }, { '-', "1333" }, { '/', "0046" }, { '%', "0046 0605 4140" }, { '*', "0440 0044" }, // * is a times sign
            { '<', "461340" }, { '>', "063300" }, { '.', "2021" }, { ',', "2110" }, { ':', "2122 2425" }, { '!', "2622 2021" }, { '\'', "2625" },
        };

        static readonly float[][] Glyphs = Parse();

        /// <summary>Lines as x0,y0,x1,y1 on a grid 0..1 wide and 0..1.5 high. Null for a space.</summary>
        public static float[] Get(char c) => c < Glyphs.Length ? Glyphs[c] : null;

        static bool IsNarrow(char c) => c == 'I' || c == '1' || c == '.' || c == ',' || c == ':' || c == '!' || c == '\'';
        public static float Width(char c) => IsNarrow(c) ? (c == '1' ? 0.45f : NarrowWidth) : c == ' ' ? 0.55f : 1f;
        /// <summary>Shift that moves a narrow glyph, drawn in the middle of the grid, into its slimmer cell.</summary>
        public static float Offset(char c) => IsNarrow(c) ? (c == '1' ? -0.25f : NarrowWidth * 0.5f - 0.5f) : 0f;

        public static float Measure(string text)
        {
            float width = 0f;
            for (int i = 0; i < text.Length; i++) width += Width(text[i]) + (i > 0 ? Gap : 0f);
            return width;
        }

        static float[][] Parse()
        {
            var glyphs = new float[128][];
            var lines = new List<float>();
            foreach (var pair in Source)
            {
                lines.Clear();
                foreach (string stroke in pair.Value.Split(' '))
                    for (int i = 0; i + 3 < stroke.Length; i += 2)
                        for (int n = 0; n < 4; n++) lines.Add((stroke[i + n] - '0') * 0.25f);
                glyphs[pair.Key] = lines.ToArray();
            }
            return glyphs;
        }
    }
}
