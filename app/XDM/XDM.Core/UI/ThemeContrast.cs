// © Mayanktaker Computers & Web Development | https://mayanktaker.com

// ThemeContrast — WCAG relative-luminance math shared by every frontend, so a
// colour scheme's accent can never be paired with text that cannot be read.
// Pure functions only (no UI toolkit). GTK 4 folds InkFor/HoverFor into its
// accent_foreground and accent_hover tokens, LinkTextFor into link_text,
// MutedTextFor into meta_text, and WPF maps InkFor onto AccentForegroundBrush.
// GTK 3 needs none of it: it leaves every control to Adwaita and tints
// selections instead of filling them (scripts/theme-native.py).
//
// The floor is 4.5:1 — WCAG AA for body text. Accent-painted surfaces carry
// semibold control labels at 11-14px, which is below the 18.66px-bold / 24px
// large-text size, so the 3.0:1 exemption does not apply. Body copy on plain
// surfaces already used 4.5:1, so every readable pair shares one floor now.
// Non-text indicators such as a keyboard focus ring carry the 3.0:1 floor
// (WCAG 1.4.11); they are not text and must not be measured as such.
using System;

namespace XDM.Core.UI
{
    public static class ThemeContrast
    {
        // Minimum contrast for a label painted directly on a scheme accent fill
        public const double MinControlContrast = 4.5;
        // Minimum contrast for a non-text indicator (focus ring, icon boundary), WCAG 1.4.11
        public const double MinNonTextContrast = 3.0;
        // How far a hover moves the accent when it can stay on the deeper side
        public const double HoverScale = 0.88;
        // How far the pressed state moves the accent when it can stay deeper
        public const double ActiveScale = 0.76;
        // How many steps a link ink may travel away from its accent before stopping
        public const int LinkStepLimit = 48;
        // Text on a fill too bright for white, and on a fill too deep for ink
        public const string DarkInkHex = "#1a1a1a";
        public const string LightInkHex = "#ffffff";
        // Last-resort ink for a mid-luminance fill that neither of the above carries
        public const string BlackInkHex = "#000000";
        // Quiet body ink (row meta, counts) for each tone before any surface step
        public const string MutedInkDarkHex = "#9a9a9a";
        public const string MutedInkLightHex = "#5f5f5f";

        // Parses #rgb or #rrggbb into 0-255 components
        public static bool TryParseHex(string hex, out int r, out int g, out int b)
        {
            r = g = b = 0;
            if (string.IsNullOrEmpty(hex))
            {
                return false;
            }

            var value = hex.TrimStart('#');
            if (value.Length == 3)
            {
                value = new string(new[] { value[0], value[0], value[1], value[1], value[2], value[2] });
            }
            if (value.Length != 6)
            {
                return false;
            }

            return int.TryParse(value.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out r)
                && int.TryParse(value.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out g)
                && int.TryParse(value.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out b);
        }

        // WCAG 2.1 relative luminance of a single colour
        public static bool TryLuminance(string hex, out double luminance)
        {
            luminance = 0;
            if (!TryParseHex(hex, out var r, out var g, out var b))
            {
                return false;
            }

            luminance = 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
            return true;

            // One sRGB channel on the linear-light scale
            double Channel(int value)
            {
                var c = value / 255.0;
                return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
        }

        // WCAG contrast ratio between two colours (1.0 = identical, 21.0 = black on white)
        public static bool TryContrast(string foregroundHex, string backgroundHex, out double ratio)
        {
            ratio = 0;
            if (!TryLuminance(foregroundHex, out var a) || !TryLuminance(backgroundHex, out var b))
            {
                return false;
            }

            var lighter = Math.Max(a, b);
            var darker = Math.Min(a, b);
            ratio = (lighter + 0.05) / (darker + 0.05);
            return true;
        }

        // Ink for a label sitting on the given fill: white while it clears the
        // floor, near-black once the fill is too bright for white, and pure black
        // for a mid-luminance fill (Midnight Violet) that only black can carry
        public static string InkFor(string fillHex)
        {
            if (TryContrast(LightInkHex, fillHex, out var onWhite) && onWhite >= MinControlContrast)
            {
                return LightInkHex;
            }
            if (TryContrast(DarkInkHex, fillHex, out var onDark) && onDark >= MinControlContrast)
            {
                return DarkInkHex;
            }
            return TryContrast(BlackInkHex, fillHex, out var onBlack) && onBlack >= MinControlContrast
                ? BlackInkHex
                : DarkInkHex;
        }

        // Readable text ink: the seed while it clears the floor on every given
        // surface, then stepped away from those surfaces (darker on a light tone,
        // lighter on a dark one) until it does
        public static string ReadableTextFor(string inkHex, bool dark, params string[] surfaceHexes)
        {
            var candidate = inkHex;
            for (var step = 0; step <= LinkStepLimit; step++)
            {
                if (ReadableOnEvery(candidate, surfaceHexes))
                {
                    return candidate;
                }
                candidate = Nudge(candidate, underLightInk: !dark);
            }
            return candidate;
        }

        // Readable link ink: the accent itself while it clears the floor on every
        // given surface, then stepped away from those surfaces
        public static string LinkTextFor(string accentHex, bool dark, params string[] surfaceHexes)
            => ReadableTextFor(accentHex, dark, surfaceHexes);

        // Muted body ink (row meta, counts) that stays readable on every given
        // surface, so a scheme with tinted surfaces cannot mute it below the floor
        public static string MutedTextFor(bool dark, params string[] surfaceHexes)
            => ReadableTextFor(dark ? MutedInkDarkHex : MutedInkLightHex, dark, surfaceHexes);

        // A hover fill that keeps InkFor(accent) readable: the deeper accent while
        // it clears the floor, and a step away from the ink when it cannot
        public static string HoverFor(string accentHex)
        {
            var ink = InkFor(accentHex);
            var inkIsLight = ink == LightInkHex;
            var deeper = Scale(accentHex, HoverScale);
            if (TryContrast(deeper, ink, out var ratio) && ratio >= MinControlContrast + 0.2)
            {
                return deeper;
            }

            // Fall back to nudging the accent away from its ink until it reads
            var candidate = accentHex;
            for (var step = 0; step < 24; step++)
            {
                candidate = Nudge(candidate, inkIsLight);
                if (TryContrast(candidate, ink, out var current) && current >= MinControlContrast + 0.2)
                {
                    return candidate;
                }
            }
            return candidate;
        }

        // The pressed fill: one step further from the ink than the hover, so the
        // generated GTK 3 active step and this rule cannot disagree
        public static string ActiveFor(string accentHex)
        {
            var ink = InkFor(accentHex);
            var deeper = Scale(accentHex, ActiveScale);
            if (TryContrast(deeper, ink, out var ratio) && ratio >= MinControlContrast)
            {
                return deeper;
            }
            return Nudge(HoverFor(accentHex), ink == LightInkHex);
        }

        // Multiplies every channel by factor, clamped to a valid hex
        public static string Scale(string hex, double factor)
        {
            if (!TryParseHex(hex, out var r, out var g, out var b))
            {
                return hex;
            }
            return $"#{Clamp(r * factor):x2}{Clamp(g * factor):x2}{Clamp(b * factor):x2}";

            // Rounds a scaled channel back into 0-255 (round, not truncate, so the
            // value matches scripts/theme-native.py bit for bit)
            int Clamp(double value) => value < 0 ? 0 : value > 255 ? 255 : (int)Math.Round(value);
        }

        // Paints a translucent fill over an opaque surface and returns the flattened
        // hex, the way GTK's alpha() composites a selected-row tint over its view
        public static string Composite(string fillHex, double alpha, string surfaceHex)
        {
            if (alpha <= 0)
            {
                return surfaceHex;
            }
            if (alpha >= 1)
            {
                return fillHex;
            }
            if (!TryParseHex(fillHex, out var fr, out var fg, out var fb)
                || !TryParseHex(surfaceHex, out var br, out var bg, out var bb))
            {
                return surfaceHex;
            }
            return $"#{Blend(fr, br):x2}{Blend(fg, bg):x2}{Blend(fb, bb):x2}";

            // One blended channel, rounded the way the GTK 4 alpha tint composites
            int Blend(int fill, int surface) =>
                (int)Math.Round(fill * alpha + surface * (1 - alpha));
        }

        // True when the ink clears the floor on every given surface
        private static bool ReadableOnEvery(string ink, string[] surfaces)
        {
            if (surfaces == null || surfaces.Length == 0)
            {
                return true;
            }
            foreach (var surface in surfaces)
            {
                if (!TryContrast(ink, surface, out var ratio) || ratio < MinControlContrast)
                {
                    return false;
                }
            }
            return true;
        }

        // Moves a fill one step away from its ink: darker under white, lighter under ink
        private static string Nudge(string hex, bool underLightInk)
        {
            if (!TryParseHex(hex, out var r, out var g, out var b))
            {
                return hex;
            }
            if (underLightInk)
            {
                r = (int)(r * 0.95);
                g = (int)(g * 0.95);
                b = (int)(b * 0.95);
            }
            else
            {
                r = Math.Min(255, r + (int)((255 - r) * 0.08));
                g = Math.Min(255, g + (int)((255 - g) * 0.08));
                b = Math.Min(255, b + (int)((255 - b) * 0.08));
            }
            return $"#{r:x2}{g:x2}{b:x2}";
        }
    }
}
