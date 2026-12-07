using System;
using UnityEngine;

namespace BitboxUI
{
    /// <summary>How a clickable control (<see cref="PixelButton"/>, <see cref="PixelDropdown"/>) currently looks.</summary>
    public enum PixelControlState { Normal, Highlighted, Pressed, Selected, Disabled }

    /// <summary>Border, fill and label colours for one <see cref="PixelControlState"/>.</summary>
    [Serializable]
    public struct PixelColorSet
    {
        public Color border;
        public Color fill;
        public Color label;

        public PixelColorSet(Color border, Color fill, Color label)
        {
            this.border = border;
            this.fill = fill;
            this.label = label;
        }
    }

    /// <summary>
    /// The package's default control colours, and helpers that derive the state colours of clickable
    /// controls from one base look, so buttons, dropdowns and your own controls restyle the same way.
    /// </summary>
    public static class PixelColors
    {
        /// <summary>Default fill: the package's dark blue.</summary>
        public static readonly Color DefaultFill = new Color32(20, 24, 46, 255);

        /// <summary>Default accent (selected border, dropdown highlight and check mark): gold.</summary>
        public static readonly Color DefaultAccent = new Color32(242, 179, 61, 255);

        /// <summary>Hover: the same border and label over a fill raised by <paramref name="brighten"/>.</summary>
        public static PixelColorSet Highlighted(PixelColorSet normal, float brighten = 0.2f) =>
            new PixelColorSet(normal.border, Brighten(normal.fill, brighten), normal.label);

        /// <summary>Held down: a darker fill (scaled by <paramref name="darken"/>), with the label eased toward it.</summary>
        public static PixelColorSet Pressed(PixelColorSet normal, float darken = 0.6f)
        {
            Color f = Scale(normal.fill, darken);
            return new PixelColorSet(normal.border, f, Color.Lerp(normal.label, f, 0.15f));
        }

        /// <summary>Keyboard/gamepad focus (or open): an <paramref name="accent"/> border over a slightly brighter fill.</summary>
        public static PixelColorSet Selected(PixelColorSet normal, Color accent, float brighten = 0.1f) =>
            new PixelColorSet(accent, Brighten(normal.fill, brighten), normal.label);

        /// <summary>Not interactable: greyed and dimmed toward the fill.</summary>
        public static PixelColorSet Disabled(PixelColorSet normal)
        {
            Color f = Scale(Desaturate(normal.fill, 0.6f), 0.8f);
            return new PixelColorSet(Color.Lerp(Desaturate(normal.border, 0.6f), f, 0.6f), f,
                                     Color.Lerp(Desaturate(normal.label, 0.6f), f, 0.55f));
        }

        /// <summary>Raise the brightness; past full brightness, wash toward white instead.</summary>
        public static Color Brighten(Color c, float amount)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            float nv = v + amount;
            if (nv > 1f) { s = Mathf.Max(0f, s - (nv - 1f)); nv = 1f; }
            Color r = Color.HSVToRGB(h, s, nv);
            r.a = c.a;
            return r;
        }

        /// <summary>Multiply the RGB channels by <paramref name="k"/>, keeping alpha.</summary>
        public static Color Scale(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        /// <summary>Blend toward the colour's own grey by <paramref name="amount"/> (0–1), keeping alpha.</summary>
        public static Color Desaturate(Color c, float amount)
        {
            float grey = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            Color r = Color.Lerp(c, new Color(grey, grey, grey, c.a), amount);
            r.a = c.a;
            return r;
        }

        /// <summary>The same colour with alpha <paramref name="a"/>.</summary>
        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
