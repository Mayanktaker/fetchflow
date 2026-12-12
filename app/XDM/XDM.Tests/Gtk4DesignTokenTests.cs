// © Mayanktaker Computers & Web Development | https://mayanktaker.com
// Guards the GTK 4 stylesheets against the scales every other frontend is held
// to: spacing/type from DesignTokens, the shared corner-radius list, and colour
// that must come from a declared token. Off-scale values had drifted in (3px
// padding, 10px and 10.5px type, a 99px pill) and status/pill text was painted
// from raw hex, because GTK 4 CSS had no test at all.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using XDM.Core.UI;

namespace XDM.Tests
{
    [TestClass]
    public class Gtk4DesignTokenTests
    {
        private static string Root
        {
            get
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
                    dir = dir.Parent;
                Assert.IsNotNull(dir, "Could not locate repo root (AGENTS.md)");
                return dir.FullName;
            }
        }

        private static string Gtk4Dir =>
            Path.Combine(Root, "app", "XDM", "XDM.Gtk4.UI", "theme");

        // Comments removed so prose numbers cannot be read as CSS
        private static string StripComments(string css) =>
            Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);

        // Every px number declared by the given property names
        private static IEnumerable<int> Pixels(string css, string propertyPattern)
        {
            var stripped = StripComments(css);
            foreach (Match declaration in Regex.Matches(stripped,
                @"(?<![\w-])" + propertyPattern + @"\s*:\s*([^;]+);"))
            {
                foreach (Match px in Regex.Matches(declaration.Groups[1].Value, @"(\d+)px"))
                {
                    yield return int.Parse(px.Groups[1].Value);
                }
            }
        }

        // Every font-size value, with the unit it was declared in
        private static IEnumerable<(double Value, string Unit)> FontSizes(string css)
        {
            var stripped = StripComments(css);
            foreach (Match declaration in Regex.Matches(stripped,
                @"(?<![\w-])font-size\s*:\s*([^;]+);"))
            {
                foreach (Match size in Regex.Matches(declaration.Groups[1].Value,
                    @"(\d+(?:\.\d+)?)(px|pt|rem|em)"))
                {
                    yield return (double.Parse(size.Groups[1].Value,
                            System.Globalization.CultureInfo.InvariantCulture),
                        size.Groups[2].Value);
                }
            }
        }

        // CSS points back to design-token pixels at the 96dpi baseline (1pt = 4/3px)
        private static double PointsToPixels(double pt) => pt * 4.0 / 3.0;

        // Declarations of one selector's rules, later declarations winning
        private static Dictionary<string, string> RuleProperties(string css, string selector)
        {
            var properties = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match rule in Regex.Matches(StripComments(css), @"([^{}]+)\{([^{}]*)\}"))
            {
                var selectors = rule.Groups[1].Value.Split(',')
                    .Select(part => part.Trim());
                if (!selectors.Contains(selector, StringComparer.Ordinal))
                {
                    continue;
                }
                foreach (Match declaration in Regex.Matches(rule.Groups[2].Value,
                    @"(?<![\w-])([\w-]+)\s*:\s*([^;]+);"))
                {
                    properties[declaration.Groups[1].Value] = declaration.Groups[2].Value.Trim();
                }
            }
            return properties;
        }

        // D8: the footer shortcut and every footer button must offer a 24px target
        [TestMethod]
        public void EveryGtk4Theme_HasTwentyFourPixelFooterTargets()
        {
            var failures = new List<string>();

            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var name = Path.GetFileName(file);
                var css = File.ReadAllText(file);
                foreach (var selector in new[] { ".activity-button", ".bottom-bar button" })
                {
                    var minHeight = RuleProperties(css, selector)
                        .TryGetValue("min-height", out var value) ? value : null;
                    if (!string.Equals(minHeight, "24px", StringComparison.Ordinal))
                    {
                        failures.Add($"{name}: {selector} min-height is {minHeight ?? "unset"}, not 24px");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "footer controls must meet the 24px target floor:\n"
                + string.Join("\n", failures));
        }

        // D7: the row actions must be focusable, keep hover reveal, and not pin
        // themselves visible after a pointer click
        [TestMethod]
        public void Gtk4DownloadRows_ExposeKeyboardReachableActions()
        {
            var path = Path.Combine(Root, "app", "XDM", "XDM.Gtk4.UI", "Downloads",
                "DownloadListView.cs");
            var source = File.ReadAllText(path);
            var failures = new List<string>();

            foreach (var action in new[] { "quick", "quickFolder", "quickDelete" })
            {
                if (!Regex.IsMatch(source, @"\b" + action + @"\.Focusable\s*=\s*true\s*;"))
                {
                    failures.Add($"{action} is not focusable");
                }
                if (!Regex.IsMatch(source, @"\b" + action + @"\.FocusOnClick\s*=\s*false\s*;"))
                {
                    failures.Add($"{action} would take widget focus on click");
                }
            }
            if (Regex.IsMatch(source, @"\.Focusable\s*=\s*false\s*;"))
            {
                failures.Add("a row action is not focusable");
            }
            if (!source.Contains("EventControllerFocus.New()"))
            {
                failures.Add("the row does not listen for keyboard focus");
            }

            Assert.AreEqual(0, failures.Count,
                "download row actions must be reachable from the keyboard without "
                + "sticking open after a click:\n" + string.Join("\n", failures));
        }

        // Every gap, type size and radius must come from the shared scales
        [TestMethod]
        public void EveryGtk4Theme_UsesOnlyScaleSpacingTypeAndRadius()
        {
            var spacing = new HashSet<int>(DesignTokens.Spacing);
            var type = new HashSet<int>(DesignTokens.TypeScale);
            var radius = new HashSet<int>(DesignTokens.Radius);
            var failures = new List<string>();

            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var name = Path.GetFileName(file);
                var css = File.ReadAllText(file);

                foreach (var px in Pixels(css, @"(?:padding|margin)(?:-(?:top|right|bottom|left))?")
                    .Where(px => !spacing.Contains(px)).Distinct())
                {
                    failures.Add($"{name}: {px}px is not on the spacing scale ("
                        + string.Join(", ", DesignTokens.Spacing) + ")");
                }

                // D9: type must be painted in pt so gtk-xft-dpi (the desktop's
                // text-scaling factor) scales it. A px font-size is pinned to
                // 100%, and any pt value must still land on a TypeScale step at
                // the 96dpi baseline (1pt = 4/3px), so the scale stays enforced.
                foreach (var (value, unit) in FontSizes(css))
                {
                    if (unit != "pt")
                    {
                        failures.Add($"{name}: font-size {value:0.##}{unit} is an "
                            + "absolute size that ignores the desktop text scale (use pt)");
                        continue;
                    }

                    var px = PointsToPixels(value);
                    if (Math.Abs(px - Math.Round(px)) > 0.001
                        || !type.Contains((int)Math.Round(px)))
                    {
                        failures.Add($"{name}: {value:0.##}pt is {px:0.##}px at 96dpi, "
                            + "which is not on the type scale ("
                            + string.Join(", ", DesignTokens.TypeScale) + ")");
                    }
                }

                foreach (var px in Pixels(css, "border-radius")
                    .Where(px => !radius.Contains(px)).Distinct())
                {
                    failures.Add($"{name}: {px}px is not a design-system radius ("
                        + string.Join(", ", DesignTokens.Radius) + ")");
                }
            }

            Assert.AreEqual(0, failures.Count,
                "GTK 4 themes must draw every gap, type size and radius from DesignTokens:\n"
                + string.Join("\n", failures.Take(20)));
        }

        // A defined colour token that is never referenced is dead weight
        [TestMethod]
        public void EveryGtk4Theme_HasNoUnusedColorToken()
        {
            var failures = new List<string>();

            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var name = Path.GetFileName(file);
                var css = StripComments(File.ReadAllText(file));
                foreach (Match token in Regex.Matches(css, @"@define-color\s+([a-z_]+)\s+"))
                {
                    var uses = Regex.Matches(css, "@" + token.Groups[1].Value + @"\b").Count;
                    if (uses == 0)
                    {
                        failures.Add($"{name}: @{token.Groups[1].Value} is defined but never used");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "GTK 4 themes must not define unused colour tokens:\n"
                + string.Join("\n", failures));
        }

        // The status and pill ink every badge/pill rule relies on must exist in
        // both modes under the agreed names, or a tone silently falls back
        [TestMethod]
        public void EveryGtk4Theme_DeclaresStatusAndPillTextTokens()
        {
            var required = new[]
            {
                "status_active_text", "status_ready_text", "status_idle_text",
                "pill_active_text", "pill_paused_text", "pill_failed_text", "pill_downloading_text",
            };
            var failures = new List<string>();

            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var name = Path.GetFileName(file);
                var css = StripComments(File.ReadAllText(file));
                foreach (var token in required)
                {
                    if (!Regex.IsMatch(css, @"@define-color\s+" + token + @"\s+#[0-9a-fA-F]{3,8};"))
                    {
                        failures.Add($"{name}: @{token} is not declared");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "each GTK 4 theme must declare the shared status and pill ink tokens:\n"
                + string.Join("\n", failures));
        }

        // Colour in a rule must come from a declared token, so the contrast guards
        // can resolve it and a raw hex cannot slip back in unnoticed
        [TestMethod]
        public void EveryGtk4Theme_DeclaresEveryRuleColour()
        {
            var failures = new List<string>();

            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var name = Path.GetFileName(file);
                var css = StripComments(File.ReadAllText(file));

                // Token declarations are the one place a literal colour may live
                var rulesOnly = Regex.Replace(css, @"@define-color\s+[a-z_]+\s+[^;]+;", "");
                foreach (Match hex in Regex.Matches(rulesOnly, @"#[0-9a-fA-F]{3,8}"))
                {
                    failures.Add($"{name}: raw {hex.Value} colour in a rule");
                }
            }

            Assert.AreEqual(0, failures.Count,
                "GTK 4 rules must reference declared colour tokens, not raw hex:\n"
                + string.Join("\n", failures.Take(20)));
        }

        // The ApplyColorScheme body, so the wiring guard cannot match prose comments
        private static string ApplyColorSchemeBody()
        {
            var path = Path.Combine(Root, "app", "XDM", "XDM.Gtk4.UI", "Gtk4Theme.cs");
            var source = File.ReadAllText(path);
            var start = source.IndexOf("private static string ApplyColorScheme", StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, "Gtk4Theme.ApplyColorScheme was not found");
            var end = source.IndexOf("\n        }", start, StringComparison.Ordinal);
            Assert.IsTrue(end > start, "Gtk4Theme.ApplyColorScheme has no method close");
            return source.Substring(start, end - start);
        }

        // The surfaces the runtime rewrite paints a scheme's link and meta ink on
        private static string[] SchemeSurfaces(ColorSchemeDefinition scheme)
        {
            var (viewBg, viewFinishedBg) = ColorSchemeTable.ListSurfaces(scheme);
            return new[]
            {
                viewBg, viewFinishedBg, scheme.CardBackgroundHex, scheme.HoverBackgroundHex,
                Composite(scheme.AccentHex, 0.20, viewBg),
            };
        }

        // Blends a translucent fill over an opaque surface as GTK alpha() does
        private static string Composite(string fillHex, double alpha, string surfaceHex)
        {
            if (!ThemeContrast.TryParseHex(fillHex, out var fr, out var fg, out var fb)
                || !ThemeContrast.TryParseHex(surfaceHex, out var sr, out var sg, out var sb))
                return null;
            return $"#{Blend(fr, sr):x2}{Blend(fg, sg):x2}{Blend(fb, sb):x2}";

            // One rounded channel of the composite
            int Blend(int fill, int surface) => (int)Math.Round(fill * alpha + surface * (1 - alpha));
        }

        // D4: a scheme switch must repaint the list surfaces, not leave the neutral
        // fallbacks in place. Midnight Violet measured #232323/#1f1f1f in GTK 4
        // against GTK 3's #1c1928/#161420, so the mapping is pinned per scheme.
        [TestMethod]
        public void EveryGtk4Scheme_SurfacesFollowTheColorSchemeTable()
        {
            var failures = new List<string>();

            foreach (var dark in new[] { false, true })
            {
                var schemes = dark ? ColorSchemeTable.DarkSchemes : ColorSchemeTable.LightSchemes;
                foreach (var scheme in schemes)
                {
                    var (viewBg, viewFinishedBg) = ColorSchemeTable.ListSurfaces(scheme);
                    if (!string.Equals(viewBg, scheme.AlternateBackgroundHex, StringComparison.Ordinal))
                    {
                        failures.Add($"{scheme.Id}: view_bg {viewBg} is not the scheme view tone "
                            + scheme.AlternateBackgroundHex);
                    }
                    if (!string.Equals(viewFinishedBg, scheme.BaseSurfaceHex, StringComparison.Ordinal))
                    {
                        failures.Add($"{scheme.Id}: view_finished_bg {viewFinishedBg} is not the scheme window tone "
                            + scheme.BaseSurfaceHex);
                    }

                    var surfaces = SchemeSurfaces(scheme);
                    var meta = ThemeContrast.MutedTextFor(dark, surfaces);
                    foreach (var surface in surfaces)
                    {
                        if (!ThemeContrast.TryContrast(meta, surface, out var ratio)
                            || ratio < ThemeContrast.MinControlContrast)
                        {
                            failures.Add($"{scheme.Id}: meta_text {meta} on {surface} is {ratio:0.00}:1");
                        }
                    }

                    // Completed recedes in both modes, as docs/design.md claims
                    if (ThemeContrast.TryLuminance(viewBg, out var viewLum)
                        && ThemeContrast.TryLuminance(viewFinishedBg, out var finishedLum)
                        && (dark ? finishedLum >= viewLum : finishedLum <= viewLum))
                    {
                        failures.Add($"{scheme.Id}: finished {viewFinishedBg} does not recede from view {viewBg}");
                    }
                }
            }

            // ApplyColorScheme must actually rewrite the tokens, and the surfaces
            // must land before the @link_text derived from them (Task 3 handoff)
            var body = ApplyColorSchemeBody();
            foreach (var token in new[] { "view_bg", "view_finished_bg", "meta_text", "link_text" })
            {
                if (body.IndexOf("ReplaceToken(css, \"" + token + "\"", StringComparison.Ordinal) < 0)
                {
                    failures.Add($"ApplyColorScheme does not rewrite @{token}");
                }
            }
            var viewAt = body.IndexOf("ReplaceToken(css, \"view_bg\"", StringComparison.Ordinal);
            var linkAt = body.IndexOf("ReplaceToken(css, \"link_text\"", StringComparison.Ordinal);
            if (viewAt >= 0 && linkAt >= 0 && viewAt > linkAt)
            {
                failures.Add("ApplyColorScheme derives @link_text before the surfaces it is measured on");
            }
            // The link ink must be measured on the scheme surfaces, not the
            // stylesheet's pre-rewrite values (the Task 3 handoff)
            var linkCall = body.IndexOf("ThemeContrast.LinkTextFor(", StringComparison.Ordinal);
            var linkArgs = linkCall < 0 ? "" : body.Substring(linkCall, Math.Min(220, body.Length - linkCall));
            if (linkCall >= 0 && !linkArgs.Contains("viewBg"))
            {
                failures.Add("ApplyColorScheme derives @link_text from the stylesheet surfaces, not the scheme");
            }
            // ...and the surfaces themselves must come from the shared mapping and
            // the shared muted derivation, not an inlined (or inverted) hex
            if (!body.Contains("ColorSchemeTable.ListSurfaces("))
            {
                failures.Add("ApplyColorScheme does not map its surfaces through ColorSchemeTable.ListSurfaces");
            }
            if (!body.Contains("ThemeContrast.MutedTextFor("))
            {
                failures.Add("ApplyColorScheme does not derive @meta_text through ThemeContrast.MutedTextFor");
            }
            // The selected row tint is one of the surfaces the muted ink must clear
            if (!body.Contains("ThemeContrast.Composite("))
            {
                failures.Add("ApplyColorScheme does not measure the selected-row tint it composites");
            }

            // Both stylesheets expose the three tokens; their static values remain
            // the pre-scheme fallback, so their readability is covered separately
            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var css = StripComments(File.ReadAllText(file));
                foreach (var token in new[] { "view_bg", "view_finished_bg", "meta_text" })
                {
                    if (!Regex.IsMatch(css, @"@define-color\s+" + token + @"\s+#[0-9a-fA-F]{3,8};"))
                    {
                        failures.Add($"{Path.GetFileName(file)}: @{token} is not declared");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "GTK 4 list surfaces and muted meta ink must follow the active scheme:\n"
                + string.Join("\n", failures.Take(20)));

            // One known muted derivation per tone, so a seed change is visible; the
            // Midnight Violet pair is the drift the audit measured
            var defaultDark = ColorSchemeTable.GetScheme(true, ColorSchemeTable.DefaultDarkSchemeIndex);
            var defaultLight = ColorSchemeTable.GetScheme(false, ColorSchemeTable.DefaultLightSchemeIndex);
            Assert.AreEqual("#a2a2a2", ThemeContrast.MutedTextFor(true, SchemeSurfaces(defaultDark)));
            Assert.AreEqual("#5f5f5f", ThemeContrast.MutedTextFor(false, SchemeSurfaces(defaultLight)));
            var violet = ColorSchemeTable.ListSurfaces(ColorSchemeTable.DarkSchemes[1]);
            Assert.AreEqual("#1c1928", violet.ViewBg, "Midnight Violet view must match GTK 3");
            Assert.AreEqual("#161420", violet.ViewFinishedBg, "Midnight Violet finished view must match GTK 3");
        }

        // Both modes must expose the same token names, or a scheme will half-apply
        [TestMethod]
        public void EveryGtk4Theme_DefinesTheSameColorTokens()
        {
            var sets = new List<(string Name, HashSet<string> Tokens)>();

            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var css = StripComments(File.ReadAllText(file));
                var tokens = Regex.Matches(css, @"@define-color\s+([a-z_]+)\s+")
                    .Select(m => m.Groups[1].Value)
                    .ToHashSet(StringComparer.Ordinal);
                sets.Add((Path.GetFileName(file), tokens));
            }

            Assert.AreEqual(2, sets.Count, "Expected one GTK 4 stylesheet per mode");
            var expected = sets[0].Tokens;
            foreach (var (name, tokens) in sets.Skip(1))
            {
                CollectionAssert.AreEquivalent(expected.ToList(), tokens.ToList(),
                    name + " declares a different token set than " + sets[0].Name);
            }
        }

        // Reduced motion must be gated in code: prefers-reduced-motion only parses on
        // GTK 4.21.1+, so Ubuntu 24.04's 4.14 ignored the media query and kept pulsing
        [TestMethod]
        public void EveryGtk4Theme_GatesReducedMotionInCodeAndCss()
        {
            var failures = new List<string>();

            foreach (var file in Directory.GetFiles(Gtk4Dir, "gtk4-*.css"))
            {
                var name = Path.GetFileName(file);
                var css = StripComments(File.ReadAllText(file));
                if (!Regex.IsMatch(css, @"\.reduce-motion\s+\.title-pulse\s*\{[^}]*animation:\s*none\s*;"))
                {
                    failures.Add($"{name}: no .reduce-motion .title-pulse animation: none rule");
                }
            }

            var source = File.ReadAllText(Path.Combine(Root, "app", "XDM", "XDM.Gtk4.UI", "Gtk4Theme.cs"));
            if (!source.Contains("GtkEnableAnimations", StringComparison.Ordinal))
            {
                failures.Add("Gtk4Theme does not read Gtk.Settings.GtkEnableAnimations");
            }
            if (!Regex.IsMatch(source, @"ReduceMotionClass\s*=\s*""reduce-motion"""))
            {
                failures.Add("Gtk4Theme does not define the reduce-motion class name");
            }
            if (!Regex.IsMatch(source, @"AddCssClass\(ReduceMotionClass\)"))
            {
                failures.Add("Gtk4Theme never adds the reduce-motion class");
            }
            if (!Regex.IsMatch(source, @"ApplyMotionPreference\(anchor\)"))
            {
                failures.Add("Gtk4Theme.ApplyMode never applies the motion preference");
            }

            Assert.AreEqual(0, failures.Count,
                "reduced motion must work on every supported GTK 4 release:\n"
                + string.Join("\n", failures));
        }

        // Tab must enter the selected download row, not always the first row
        [TestMethod]
        public void Gtk4DownloadRows_UseItemTabBehavior()
        {
            var path = Path.Combine(Root, "app", "XDM", "XDM.Gtk4.UI", "Downloads", "DownloadListView.cs");
            var source = File.ReadAllText(path);
            Assert.IsTrue(Regex.IsMatch(source, @"view\.TabBehavior\s*=\s*ListTabBehavior\.Item\s*;"),
                "the download list must tab into the selected row (ListTabBehavior.Item)");
        }

        // The inline search highlight sits on the selected row tint as well, so its
        // ink must clear the floor there (the hover case was ledgered at 4.20:1)
        [TestMethod]
        public void EveryGtk4Scheme_SearchHighlightClearsTheSelectedRow()
        {
            var path = Path.Combine(Root, "app", "XDM", "XDM.Gtk4.UI", "Downloads", "DownloadListView.cs");
            var source = File.ReadAllText(path);
            var start = source.IndexOf("private static string ReadableSearchAccent", StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, "DownloadListView.ReadableSearchAccent was not found");
            var end = source.IndexOf("\n        }", start, StringComparison.Ordinal);
            Assert.IsTrue(end > start, "ReadableSearchAccent has no method close");
            var body = source.Substring(start, end - start);

            Assert.IsTrue(body.Contains("ThemeContrast.Composite(", StringComparison.Ordinal)
                && body.Contains("ColorSchemeTable.ListSurfaces(", StringComparison.Ordinal),
                "ReadableSearchAccent must measure the selected-row tint, not only card/hover");

            var failures = new List<string>();
            foreach (var dark in new[] { false, true })
            {
                foreach (var scheme in dark ? ColorSchemeTable.DarkSchemes : ColorSchemeTable.LightSchemes)
                {
                    var (viewBg, _) = ColorSchemeTable.ListSurfaces(scheme);
                    var selected = Composite(scheme.AccentHex, 0.20, viewBg);
                    var ink = ThemeContrast.LinkTextFor(scheme.AccentHex, dark,
                        scheme.CardBackgroundHex, scheme.HoverBackgroundHex, selected);
                    foreach (var surface in new[]
                             { scheme.CardBackgroundHex, scheme.HoverBackgroundHex, selected })
                    {
                        if (!ThemeContrast.TryContrast(ink, surface, out var ratio)
                            || ratio < ThemeContrast.MinControlContrast)
                        {
                            failures.Add($"{scheme.Id}: search ink {ink} on {surface} is {ratio:0.00}:1");
                        }
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "the search highlight must clear the floor on the selected row:\n"
                + string.Join("\n", failures.Take(20)));
        }
    }
}
