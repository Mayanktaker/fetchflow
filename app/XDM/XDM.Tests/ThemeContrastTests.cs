// © Mayanktaker Computers & Web Development | https://mayanktaker.com
// Guards the design-system contrast floor across every frontend.
//
// What went wrong and is pinned here:
//  - all 7 GTK 3 dark themes painted the toolbar search text in the SAME hex as
//    the field behind it (1.00:1, invisible) after the field was re-tinted,
//  - accent-filled buttons/rows in the bright schemes paired white labels with
//    fills as low as 1.67:1, and the bevel gradient's light end made it worse,
//  - the GTK 4 accent was applied to native controls while the ink stayed white,
//  - the GTK 4 extension badge and transfer pills painted 11px status text from
//    raw hex, measuring as low as 2.79:1 on the view surface,
//  - GTK 4 links reused the accent fill as text and measured 3.19:1 on the
//    default light view (1.82:1 for the mocha accent), instead of deriving
//    readable ink from the surface they sit on.
//
// The floor is 4.5:1 (WCAG AA body text) for labels painted on a scheme accent:
// the audit showed 11-14px semibold control text is not large text, so it may
// not lean on the 3.0:1 large-text exemption. Fields and status/pill ink carry
// the same 4.5:1.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using XDM.Core.UI;

namespace XDM.Tests
{
    [TestClass]
    public class ThemeContrastTests
    {
        // Contrast a label on a scheme accent fill must reach
        private const double LabelFloor = 4.5;
        // Contrast text typed into a field must reach (normal-size body text)
        private const double FieldFloor = 4.5;

        // Repo root, located by its AGENTS.md marker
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

        private static string Gtk3Dir => Path.Combine(Root, "app", "XDM", "XDM.Gtk.UI", "theme");
        private static string Gtk4Dir => Path.Combine(Root, "app", "XDM", "XDM.Gtk4.UI", "theme");

        // One parsed declaration block
        private sealed class Rule
        {
            public List<string> Selectors { get; set; }
            public string Body { get; set; }
            public string Source { get; set; }
        }

        private static readonly Regex RulePattern = new Regex(@"([^{}]+)\{([^{}]*)\}", RegexOptions.Singleline);
        private static readonly Regex CommentPattern = new Regex(@"/\*.*?\*/", RegexOptions.Singleline);
        private static readonly Regex BackgroundPattern =
            new Regex(@"(?<![\w-])background-color\s*:\s*(#[0-9a-fA-F]{3,8})\s*;");
        // A background that may be a token, so a token-filled rule can still be a
        // surface for the text painted on it
        private static readonly Regex TokenBackgroundPattern =
            new Regex(@"(?<![\w-])background-color\s*:\s*(@[\w-]+|#[0-9a-fA-F]{3,8})\s*;");
        private static readonly Regex ColorPattern =
            new Regex(@"(?<![\w-])color\s*:\s*(#[0-9a-fA-F]{3,8})\s*;");
        private static readonly Regex GradientPattern = new Regex(@"linear-gradient\([^)]*\)");
        private static readonly Regex HexPattern = new Regex(@"#[0-9a-fA-F]{6}");
        // A rule's text colour, literal or @token, so unresolved ink surfaces
        private static readonly Regex TextColorPattern =
            new Regex(@"(?<![\w-])color\s*:\s*([^;]+);");
        // A rule's fill value, so an opaque token and a tinted alpha() both parse
        private static readonly Regex BackgroundValuePattern =
            new Regex(@"(?<![\w-])background-color\s*:\s*([^;]+);");
        // A translucent fill, so pill ink is measured on the composite it sits on
        private static readonly Regex AlphaFillPattern =
            new Regex(@"alpha\(\s*([^,]+?)\s*,\s*([0-9.]+)\s*\)");
        // A translucent text ink, so an alpha() label is measured on its composite
        private static readonly Regex AlphaTextPattern =
            new Regex(@"(?<![\w-])color\s*:\s*alpha\(\s*@([\w-]+)\s*,\s*([0-9.]+)\s*\)\s*;");

        // Splits a stylesheet into blocks, with comments removed from selectors
        private static List<Rule> Parse(string css)
        {
            var rules = new List<Rule>();
            foreach (Match match in RulePattern.Matches(css))
            {
                rules.Add(new Rule
                {
                    Selectors = CommentPattern.Replace(match.Groups[1].Value, "")
                        .Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList(),
                    Body = match.Groups[2].Value
                });
            }
            return rules;
        }

        // Painted fills a rule can show: the solid colour plus every gradient stop
        private static List<string> Fills(string body, string fallback)
        {
            var fills = new List<string>();
            var own = BackgroundPattern.Matches(body);
            var solid = own.Count > 0 ? own[own.Count - 1].Groups[1].Value : fallback;
            if (solid != null)
            {
                fills.Add(solid);
            }
            foreach (Match gradient in GradientPattern.Matches(body))
            {
                fills.AddRange(HexPattern.Matches(gradient.Value).Cast<Match>().Select(m => m.Value));
            }
            return fills;
        }

        // The last background a selector declared before (or in) its own block
        private static Dictionary<string, string> BackgroundsBySelector(List<Rule> rules)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var rule in rules)
            {
                var matches = TokenBackgroundPattern.Matches(rule.Body);
                if (matches.Count == 0) continue;
                foreach (var selector in rule.Selectors)
                {
                    map[selector] = matches[matches.Count - 1].Groups[1].Value;
                }
            }
            return map;
        }

        // Contrast of every readable label/token pair in one stylesheet
        private static List<string> UnreadablePairs(string file, double floor, bool requireOwnBackground)
        {
            var name = Path.GetFileName(file);
            var css = File.ReadAllText(file);
            var rules = Parse(css);
            var backgrounds = BackgroundsBySelector(rules);
            var failures = new List<string>();

            foreach (var rule in rules)
            {
                // Disabled and backdrop text is deliberately quiet
                if (rule.Selectors.Any(s => s.EndsWith(":disabled") || s.EndsWith(":backdrop")))
                    continue;

                var own = BackgroundPattern.Matches(rule.Body);
                if (requireOwnBackground && own.Count == 0)
                    continue;

                var inherited = rule.Selectors
                    .Where(s => backgrounds.ContainsKey(s))
                    .Select(s => backgrounds[s])
                    .FirstOrDefault();
                var fills = Fills(rule.Body, own.Count > 0 ? null : inherited);
                if (fills.Count == 0)
                    continue;

                foreach (Match color in ColorPattern.Matches(rule.Body))
                {
                    var worst = fills
                        .Select(f => ThemeContrast.TryContrast(color.Groups[1].Value, f, out var ratio)
                            ? ratio : double.MaxValue)
                        .DefaultIfEmpty(double.MaxValue)
                        .Min();
                    if (worst < floor)
                    {
                        failures.Add($"{name}: {rule.Selectors[0]} text {color.Groups[1].Value} on "
                            + $"{fills[0]} is {worst:0.00}:1 (< {floor:0.0})");
                    }
                }
            }
            return failures;
        }

        // Every curated accent must pair with ink that clears the label floor
        [TestMethod]
        public void EverySchemeAccentCarriesReadableInkAndHover()
        {
            var failures = new List<string>();
            foreach (var (schemes, mode) in new[]
            {
                (ColorSchemeTable.DarkSchemes, "dark"),
                (ColorSchemeTable.LightSchemes, "light"),
            })
            {
                foreach (var scheme in schemes)
                {
                    var ink = ThemeContrast.InkFor(scheme.AccentHex);
                    var hover = ThemeContrast.HoverFor(scheme.AccentHex);

                    if (!ThemeContrast.TryContrast(ink, scheme.AccentHex, out var onAccent) || onAccent < LabelFloor)
                        failures.Add($"{mode}/{scheme.Id}: ink {ink} on {scheme.AccentHex} is {onAccent:0.00}:1");

                    if (!ThemeContrast.TryContrast(ink, hover, out var onHover) || onHover < LabelFloor)
                        failures.Add($"{mode}/{scheme.Id}: ink {ink} on hover {hover} is {onHover:0.00}:1");

                    if (hover == scheme.AccentHex)
                        failures.Add($"{mode}/{scheme.Id}: hover did not move off the accent");
                }
            }

            Assert.AreEqual(0, failures.Count,
                "every scheme accent must carry readable ink, in both modes:\n"
                + string.Join("\n", failures));
        }

        // No GTK 3 theme may paint text below the floor on its own surface
        [TestMethod]
        public void EveryGtk3Theme_PaintsReadableText()
        {
            var failures = new List<string>();
            foreach (var file in Directory.GetFiles(Gtk3Dir, "*.css"))
            {
                failures.AddRange(UnreadablePairs(file, LabelFloor, requireOwnBackground: false));
            }

            Assert.AreEqual(0, failures.Count,
                "theme text must stay readable against the surface it sits on:\n"
                + string.Join("\n", failures.Take(20)));
        }

        // The toolbar search field is body text: it needs the stricter floor
        [TestMethod]
        public void EveryGtk3Theme_SearchFieldTextIsReadable()
        {
            var failures = new List<string>();
            foreach (var file in Directory.GetFiles(Gtk3Dir, "*.css"))
            {
                var name = Path.GetFileName(file);
                var css = CommentPattern.Replace(File.ReadAllText(file), "");
                var field = Regex.Match(css,
                    @"entry\.toolbar-search-entry\s*\{([^{}]*)\}", RegexOptions.Singleline);
                Assert.IsTrue(field.Success, $"{name}: toolbar search field rule is missing");

                var backgrounds = BackgroundsBySelector(Parse(css));
                var fill = BackgroundPattern.Matches(field.Groups[1].Value)
                    .Cast<Match>().Select(m => m.Groups[1].Value).FirstOrDefault()
                    ?? backgrounds.GetValueOrDefault("entry.toolbar-search-entry");

                // The ink comes from the later block that only sets the colour
                var ink = Regex.Match(css,
                    @"entry\.toolbar-search-entry\s*\{\s*color:\s*(#[0-9a-fA-F]{3,8})\s*;",
                    RegexOptions.Singleline).Groups[1].Value;

                // A native-controls theme sets neither colour: Adwaita owns the pair
                if (fill == null && ink.Length == 0)
                {
                    continue;
                }

                Assert.IsNotNull(fill, $"{name}: search field sets a text colour but no background");
                Assert.IsTrue(ink.Length > 0, $"{name}: search field declares no text colour");

                if (!ThemeContrast.TryContrast(ink, fill, out var ratio) || ratio < FieldFloor)
                    failures.Add($"{name}: search text {ink} on {fill} is {ratio:0.00}:1 (< {FieldFloor:0.0})");
            }

            Assert.AreEqual(0, failures.Count,
                "the search field must be readable in every theme:\n" + string.Join("\n", failures));
        }

        // Resolves @define-color tokens so a rule's real colours can be compared
        private static Dictionary<string, string> Tokens(string css)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(css, @"@define-color\s+([\w-]+)\s+(#[0-9a-fA-F]{3,8});"))
            {
                map[m.Groups[1].Value] = m.Groups[2].Value;
            }
            return map;
        }

        // Resolves @token or a literal hex to a hex value; null when neither
        private static string ResolveColor(string value, Dictionary<string, string> tokens)
        {
            var trimmed = (value ?? "").Trim();
            if (trimmed.StartsWith("@") && tokens.ContainsKey(trimmed.Substring(1)))
            {
                return tokens[trimmed.Substring(1)];
            }
            return Regex.IsMatch(trimmed, @"^#[0-9a-fA-F]{3,8}$") ? trimmed : null;
        }

        // Blends a translucent fill over an opaque surface (GTK alpha() semantics)
        private static string Composite(string fillHex, double alpha, string surfaceHex)
        {
            if (!ThemeContrast.TryParseHex(fillHex, out var fr, out var fg, out var fb)
                || !ThemeContrast.TryParseHex(surfaceHex, out var br, out var bg, out var bb))
            {
                return null;
            }
            return $"#{Blend(fr, br)}{Blend(fg, bg)}{Blend(fb, bb)}";

            // One channel of the blend, rounded the way GTK composites it
            string Blend(int fill, int surface) =>
                ((int)Math.Round(fill * alpha + surface * (1 - alpha))).ToString("x2");
        }

        // Contrast of every resolvable label pair in a token-based stylesheet
        private static List<string> UnreadableTokenPairs(string file, double floor)
        {
            var name = Path.GetFileName(file);
            var css = File.ReadAllText(file);
            var tokens = Tokens(css);
            var rules = Parse(css);
            var backgrounds = BackgroundsBySelector(rules);
            var failures = new List<string>();

            // Substitutes @token references; alpha()/mixed values are left alone
            string Resolve(string value) =>
                value != null && value.StartsWith("@") && tokens.ContainsKey(value.Substring(1))
                    ? tokens[value.Substring(1)]
                    : null;

            // The surface the rule's text sits on: its own fill, the same selector's
            // earlier fill, or the closest ancestor selector's fill (a count label
            // inside a selected row inherits the row's accent)
            string SurfaceFor(Rule rule)
            {
                var ownBackground = TokenBackgroundPattern.Matches(rule.Body);
                if (ownBackground.Count > 0)
                {
                    var value = ownBackground[ownBackground.Count - 1].Groups[1].Value.Trim();
                    return Resolve(value) ?? value;
                }
                foreach (var selector in rule.Selectors)
                {
                    if (backgrounds.TryGetValue(selector, out var value))
                    {
                        return Resolve(value) ?? value;
                    }
                }
                foreach (var selector in rule.Selectors)
                {
                    var ancestor = selector;
                    int cut;
                    while ((cut = ancestor.LastIndexOf(' ')) > 0)
                    {
                        ancestor = ancestor.Substring(0, cut).TrimEnd(' ', '>');
                        if (backgrounds.TryGetValue(ancestor, out var value))
                        {
                            return Resolve(value) ?? value;
                        }
                    }
                }
                return null;
            }

            foreach (var rule in rules)
            {
                if (rule.Selectors.Any(s => s.EndsWith(":disabled") || s.EndsWith(":backdrop")))
                    continue;

                var solid = SurfaceFor(rule);
                if (solid == null)
                    continue;

                var fills = new List<string> { solid };
                foreach (Match g in GradientPattern.Matches(rule.Body))
                    fills.AddRange(HexPattern.Matches(g.Value).Cast<Match>().Select(m => m.Value));

                foreach (Match color in ColorPattern.Matches(rule.Body))
                {
                    var resolved = Resolve(color.Groups[1].Value.Trim());
                    if (resolved == null) continue;
                    var worst = fills.Select(f => ThemeContrast.TryContrast(resolved, f, out var r) ? r : double.MaxValue)
                        .Min();
                    if (worst < floor)
                        failures.Add($"{name}: {rule.Selectors[0]} {resolved} on {fills[0]} is {worst:0.00}:1");
                }

                // A translucent label is painted as its composite over the surface, so
                // alpha(@ink, 0.85) must be measured, not resolved to the plain token
                foreach (Match translucent in AlphaTextPattern.Matches(rule.Body))
                {
                    var token = translucent.Groups[1].Value;
                    if (!tokens.TryGetValue(token, out var ink)
                        || !double.TryParse(translucent.Groups[2].Value, NumberStyles.Float,
                            CultureInfo.InvariantCulture, out var alpha))
                    {
                        continue;
                    }
                    var fill = Composite(ink, alpha, solid);
                    if (fill == null) continue;
                    if (!ThemeContrast.TryContrast(fill, solid, out var ratio) || ratio < floor)
                    {
                        failures.Add($"{name}: {rule.Selectors[0]} alpha(@{token}, {alpha:0.##}) = {fill} "
                            + $"on {solid} is {ratio:0.00}:1");
                    }
                }
            }
            return failures;
        }

        // GTK 4 paints accent fills through the shared ink token, not a fixed white
        [TestMethod]
        public void EveryGtk4Theme_UsesTheSchemeInkToken()
        {
            var failures = new List<string>();
            foreach (var file in Directory.GetFiles(Gtk4Dir, "*.css"))
            {
                var name = Path.GetFileName(file);
                var css = File.ReadAllText(file);

                if (!Regex.IsMatch(css, @"@define-color accent_foreground #[0-9a-fA-F]{3,8};"))
                    failures.Add($"{name}: no accent_foreground token");
                if (!Regex.IsMatch(css, @"@define-color row_bg #[0-9a-fA-F]{3,8};"))
                    failures.Add($"{name}: no row_bg token");
                if (!Regex.IsMatch(css, @"@define-color row_hover #[0-9a-fA-F]{3,8};"))
                    failures.Add($"{name}: no row_hover token");

                foreach (var rule in Parse(css))
                {
                    var accentPainted = rule.Selectors.Any(s => s.Contains("suggested-action"))
                        || rule.Selectors.Any(s => s.Contains(":checked"))
                        || rule.Selectors.Any(s => s.Contains("navigation-sidebar") || s.Contains(".sidebar"));
                    if (!accentPainted) continue;
                    if (Regex.IsMatch(rule.Body, @"(?<![\w-])color:\s*#ffffff"))
                        failures.Add($"{name}: {rule.Selectors[0]} hardcodes white on the accent");
                }

                failures.AddRange(UnreadableTokenPairs(file, LabelFloor));
            }

            Assert.AreEqual(0, failures.Count,
                "GTK 4 must derive accent ink from the scheme and keep labels readable:\n"
                + string.Join("\n", failures.Take(20)));
        }

        // A link can sit on the view, the finished view, a row card or a hovered
        // row. Adwaita's own card surface (@card, used by the import/export
        // action cards) has no scheme token here, so it is a recorded gap.
        private static (string Css, Dictionary<string, string> Tokens, List<string> Surfaces) LinkTone(string fileName)
        {
            var css = File.ReadAllText(Path.Combine(Gtk4Dir, fileName));
            var tokens = Tokens(css);
            var surfaces = new[] { "view_bg", "view_finished_bg", "row_bg", "row_hover" }
                .Where(tokens.ContainsKey)
                .Select(t => tokens[t])
                .ToList();
            return (css, tokens, surfaces);
        }

        // Links are body text on the view, not a label on a fill: reusing the
        // accent measured 3.19:1 on the default light view and 1.82:1 for the
        // mocha accent, so the ink must be derived from the surface
        [TestMethod]
        public void EverySchemeToneLinkPairClearsControlFloor()
        {
            var failures = new List<string>();
            var schemes = ColorSchemeTable.DarkSchemes
                .Concat(ColorSchemeTable.LightSchemes)
                .ToList();

            foreach (var (fileName, dark) in new[]
            {
                ("gtk4-light.css", false),
                ("gtk4-dark.css", true),
            })
            {
                var (css, tokens, surfaces) = LinkTone(fileName);
                Assert.IsTrue(surfaces.Count > 0, $"{fileName}: no view surface tokens");

                // Both stylesheets must declare the token and paint links from it;
                // its static value is the tone's default-scheme fallback until
                // ApplyColorScheme rewrites it per scheme at load time
                if (!tokens.TryGetValue("link_text", out var fallback))
                {
                    failures.Add($"{fileName}: @link_text is not declared");
                }

                var linkRule = Parse(css).FirstOrDefault(r => r.Selectors.Contains("link", StringComparer.Ordinal));
                if (linkRule == null)
                {
                    failures.Add($"{fileName}: no link rule");
                }
                else if (!linkRule.Selectors.Contains(".accent", StringComparer.Ordinal)
                    || !Regex.IsMatch(linkRule.Body, @"(?<![\w-])color:\s*@link_text\s*;"))
                {
                    failures.Add($"{fileName}: link/.accent ink is not @link_text");
                }

                if (fallback != null)
                {
                    foreach (var surface in surfaces)
                    {
                        if (!ThemeContrast.TryContrast(fallback, surface, out var ratio)
                            || ratio < ThemeContrast.MinControlContrast)
                        {
                            failures.Add($"{fileName}: static link_text {fallback} on {surface} is {ratio:0.00}:1");
                        }
                    }
                }

                // The runtime derivation must clear the floor for every scheme
                // accent in this tone, including the cross-tone cases measured
                foreach (var scheme in schemes)
                {
                    var ink = ThemeContrast.LinkTextFor(scheme.AccentHex, dark, surfaces.ToArray());
                    foreach (var surface in surfaces)
                    {
                        if (!ThemeContrast.TryContrast(ink, surface, out var ratio)
                            || ratio < ThemeContrast.MinControlContrast)
                        {
                            failures.Add($"{fileName}: {scheme.Id} link {ink} on {surface} is {ratio:0.00}:1");
                        }
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "link ink must be derived from the surface and clear the control floor:\n"
                + string.Join("\n", failures.Take(20)));

            // Keep-the-accent branch: violet already clears the floor on the light
            // surfaces, so its hue must survive instead of becoming a neutral
            var light = LinkTone("gtk4-light.css");
            var darkTone = LinkTone("gtk4-dark.css");
            Assert.AreEqual("#7c3aed",
                ThemeContrast.LinkTextFor("#7c3aed", false, light.Surfaces.ToArray()),
                "a readable accent must be kept as link ink, not replaced with black or white");

            // One known derivation per tone, so the guard cannot be satisfied by
            // #000000/#ffffff: the default accent is stepped to these exact hexes
            var lightAccent = ColorSchemeTable.GetScheme(false, ColorSchemeTable.DefaultLightSchemeIndex).AccentHex;
            var darkAccent = ColorSchemeTable.GetScheme(true, ColorSchemeTable.DefaultDarkSchemeIndex).AccentHex;
            Assert.AreEqual("#296ab8", ThemeContrast.LinkTextFor(lightAccent, false, light.Surfaces.ToArray()));
            Assert.AreEqual("#609ee9", ThemeContrast.LinkTextFor(darkAccent, true, darkTone.Surfaces.ToArray()));

            // The declared static fallbacks must be those same derivations, not a
            // separate neutral that only clears the floor
            Assert.AreEqual("#296ab8", light.Tokens.GetValueOrDefault("link_text"));
            Assert.AreEqual("#609ee9", darkTone.Tokens.GetValueOrDefault("link_text"));
        }

        // The muted row meta text is body copy, so it needs the stricter floor on
        // both list surfaces and on the accent-tinted selected row (it was 3.88:1
        // on the finished list, then 4.01-4.44:1 on the selected tint)
        [TestMethod]
        public void EveryGtk4Theme_MutedTextClearsBodyFloor()
        {
            var failures = new List<string>();
            foreach (var file in Directory.GetFiles(Gtk4Dir, "*.css"))
            {
                var name = Path.GetFileName(file);
                var css = File.ReadAllText(file);
                var tokens = Tokens(css);
                var isDark = name.Contains("dark", StringComparison.OrdinalIgnoreCase);
                if (!tokens.TryGetValue("accent", out var accent)) continue;
                if (!tokens.TryGetValue("meta_text", out var meta)) continue;

                var surfaces = new List<string>();
                foreach (var surface in new[] { "view_bg", "view_finished_bg", "row_bg" })
                {
                    if (tokens.TryGetValue(surface, out var value)) surfaces.Add(value);
                }

                // The selected row paints alpha(accent, 0.20) over the list view
                if (tokens.TryGetValue("view_bg", out var view))
                {
                    surfaces.Add(Composite(accent, 0.20, view));
                }

                foreach (var surface in surfaces)
                {
                    if (!ThemeContrast.TryContrast(meta, surface, out var ratio) || ratio < FieldFloor)
                        failures.Add($"{name}: meta_text {meta} on {surface} is {ratio:0.00}:1");
                }

                // The runtime derivation must clear the floor for every scheme tone
                // on the same surfaces, selected tint included
                var schemes = isDark ? ColorSchemeTable.DarkSchemes : ColorSchemeTable.LightSchemes;
                foreach (var scheme in schemes)
                {
                    var (viewBg, viewFinishedBg) = ColorSchemeTable.ListSurfaces(scheme);
                    var selected = Composite(scheme.AccentHex, 0.20, viewBg);
                    var derived = ThemeContrast.MutedTextFor(isDark, viewBg, viewFinishedBg,
                        scheme.CardBackgroundHex, scheme.HoverBackgroundHex, selected);
                    foreach (var surface in new[]
                             { viewBg, viewFinishedBg, scheme.CardBackgroundHex, scheme.HoverBackgroundHex, selected })
                    {
                        if (!ThemeContrast.TryContrast(derived, surface, out var ratio)
                            || ratio < ThemeContrast.MinControlContrast)
                        {
                            failures.Add($"{name}: {scheme.Id} meta {derived} on {surface} is {ratio:0.00}:1");
                        }
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "muted row text must clear the body-text floor, selected tint included:\n"
                + string.Join("\n", failures.Take(20)));
        }

        // The sidebar count on the accent-filled selected row reuses the row's ink;
        // a 0.85 alpha dimmed it to 3.70:1 in 10 of 14 schemes
        [TestMethod]
        public void EveryGtk4Scheme_SelectedSidebarCountClearsTheFloor()
        {
            var failures = new List<string>();
            foreach (var (fileName, dark) in new[]
            {
                ("gtk4-light.css", false),
                ("gtk4-dark.css", true),
            })
            {
                var css = File.ReadAllText(Path.Combine(Gtk4Dir, fileName));
                var tokens = Tokens(css);
                var countRule = Parse(css).FirstOrDefault(r =>
                    r.Selectors.Any(s => s.Contains("row:selected .sidebar-count", StringComparison.Ordinal)));
                if (countRule == null)
                {
                    failures.Add($"{fileName}: no selected-row .sidebar-count rule");
                    continue;
                }

                var inkValue = TextColorPattern.Match(countRule.Body).Groups[1].Value.Trim();
                if (inkValue != "@accent_foreground")
                {
                    failures.Add($"{fileName}: selected .sidebar-count ink is '{inkValue}', "
                        + "not the plain @accent_foreground");
                }

                if (tokens.TryGetValue("accent", out var accent)
                    && tokens.TryGetValue("accent_foreground", out var ink)
                    && (!ThemeContrast.TryContrast(ink, accent, out var staticRatio)
                        || staticRatio < LabelFloor))
                {
                    failures.Add($"{fileName}: static count ink {ink} on {accent} is {staticRatio:0.00}:1");
                }

                var schemes = dark ? ColorSchemeTable.DarkSchemes : ColorSchemeTable.LightSchemes;
                foreach (var scheme in schemes)
                {
                    var derived = ThemeContrast.InkFor(scheme.AccentHex);
                    if (!ThemeContrast.TryContrast(derived, scheme.AccentHex, out var ratio)
                        || ratio < LabelFloor)
                    {
                        failures.Add($"{fileName}: {scheme.Id} count ink {derived} on "
                            + $"{scheme.AccentHex} is {ratio:0.00}:1");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "the selected sidebar count must reuse the row's readable ink:\n"
                + string.Join("\n", failures.Take(20)));
        }

        // Pills sit on row cards whose card, hover and selected fills differ per
        // scheme, and the badge sits on the window surface; each status ink must
        // clear the floor on the surfaces it is actually painted on
        [TestMethod]
        public void EveryGtk4Theme_StatusTextClearsControlFloor()
        {
            var failures = new List<string>();

            // One readable pair, or null when the ink clears the floor on the fill
            string Failure(string file, string selector, string ink, string surface, string fill)
            {
                return ThemeContrast.TryContrast(ink, fill, out var ratio)
                    && ratio >= ThemeContrast.MinControlContrast
                    ? null
                    : $"{file}: {selector} {ink} on {surface} {fill} is {ratio:0.00}:1";
            }

            foreach (var file in Directory.GetFiles(Gtk4Dir, "*.css"))
            {
                var name = Path.GetFileName(file);
                var css = File.ReadAllText(file);
                var tokens = Tokens(css);
                var isDark = name.Contains("dark", StringComparison.OrdinalIgnoreCase);
                var mode = isDark ? "dark" : "light";
                var schemes = isDark ? ColorSchemeTable.DarkSchemes : ColorSchemeTable.LightSchemes;
                var view = tokens.ContainsKey("view_bg") ? tokens["view_bg"] : null;
                if (view == null)
                {
                    failures.Add($"{name}: view_bg is not declared as a colour token");
                    continue;
                }

                foreach (var rule in Parse(css))
                {
                    var selector = rule.Selectors.FirstOrDefault(s =>
                        s.StartsWith(".extension-status-label.", StringComparison.Ordinal)
                        || s == ".status-pill"
                        || s.StartsWith(".status-pill.", StringComparison.Ordinal));
                    if (selector == null)
                    {
                        continue;
                    }

                    var inkValue = TextColorPattern.Match(rule.Body).Groups[1].Value;
                    var ink = ResolveColor(inkValue, tokens);
                    if (ink == null)
                    {
                        failures.Add($"{name}: {selector} text '{inkValue}' is not a declared colour token");
                        continue;
                    }

                    // The badge sits on the window surface of every scheme
                    if (!selector.StartsWith(".status-pill", StringComparison.Ordinal))
                    {
                        foreach (var scheme in schemes)
                        {
                            var failure = Failure(name, selector, ink, $"{mode}/{scheme.Id} base",
                                scheme.BaseSurfaceHex);
                            if (failure != null)
                            {
                                failures.Add(failure);
                            }
                        }
                        continue;
                    }

                    // A pill paints its own fill over the card, the hover tint and
                    // the accent-tinted selected row, so all three can show through
                    var fillMatch = BackgroundValuePattern.Match(rule.Body);
                    var fillValue = fillMatch.Success ? fillMatch.Groups[1].Value.Trim() : "";
                    var alphaMatch = AlphaFillPattern.Match(fillValue);
                    var tint = ResolveColor(alphaMatch.Success ? alphaMatch.Groups[1].Value : fillValue, tokens);
                    double alpha = 1.0;
                    var parsedAlpha = !alphaMatch.Success || double.TryParse(alphaMatch.Groups[2].Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out alpha);
                    if (tint == null || !parsedAlpha)
                    {
                        failures.Add($"{name}: {selector} has no resolvable pill fill");
                        continue;
                    }

                    foreach (var scheme in schemes)
                    {
                        var surfaces = new List<(string What, string Hex)>
                        {
                            ("card", scheme.CardBackgroundHex),
                            ("hover", scheme.HoverBackgroundHex),
                            ("selected", Composite(scheme.AccentHex, 0.20, view)),
                        };
                        foreach (var (what, surface) in surfaces)
                        {
                            var fill = surface == null ? null : Composite(tint, alpha, surface);
                            if (fill == null)
                            {
                                failures.Add($"{name}: {selector} {mode}/{scheme.Id} {what} fill is not resolvable");
                                continue;
                            }
                            var failure = Failure(name, selector, ink, $"{mode}/{scheme.Id} {what}", fill);
                            if (failure != null)
                            {
                                failures.Add(failure);
                            }
                        }
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "GTK 4 status and pill text must clear the control-label floor:\n"
                + string.Join("\n", failures.Take(20)));
        }

        // The stored surface tokens must describe the theme files they stand for
        [TestMethod]
        public void EverySchemeSurfaceTokenMatchesItsStylesheet()
        {
            var failures = new List<string>();
            foreach (var (schemes, mode) in new[]
            {
                (ColorSchemeTable.DarkSchemes, "dark"),
                (ColorSchemeTable.LightSchemes, "light"),
            })
            {
                foreach (var scheme in schemes)
                {
                    var file = Path.Combine(Gtk3Dir, scheme.CssFileName);
                    if (!File.Exists(file))
                    {
                        failures.Add($"{mode}/{scheme.Id}: stylesheet {scheme.CssFileName} is missing");
                        continue;
                    }

                    var css = CommentPattern.Replace(File.ReadAllText(file), "");
                    var window = Regex.Match(css, @"window,\s*dialog\s*\{([^{}]*)\}").Groups[1].Value;
                    var header = Regex.Match(css, @"headerbar\s*\{([^{}]*)\}").Groups[1].Value;
                    var sidebar = Regex.Match(css, @"list,\s*listbox,\s*list\.sidebar\s*\{([^{}]*)\}").Groups[1].Value;

                    var pairs = new (string What, string Token, string Body)[]
                    {
                        ("base surface", scheme.BaseSurfaceHex, window),
                        ("header bar", scheme.HeaderBarHex, header),
                        ("sidebar", scheme.SidebarHex, sidebar),
                    };
                    foreach (var (what, token, body) in pairs)
                    {
                        var actual = BackgroundPattern.Matches(body).Cast<Match>()
                            .Select(m => m.Groups[1].Value).FirstOrDefault();
                        if (actual != null && !string.Equals(actual, token, StringComparison.OrdinalIgnoreCase))
                        {
                            failures.Add($"{mode}/{scheme.Id}: {what} is {actual} in {scheme.CssFileName} "
                                + $"but {token} in ColorSchemeTable");
                        }
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "ColorSchemeTable surfaces must match the shipped stylesheets:\n"
                + string.Join("\n", failures));
        }

        // 14 positional rows means a transposed hex pair is a real risk, so every
        // field is validated for shape and the role groups must stay distinct
        [TestMethod]
        public void EverySchemeTokenIsWellFormedAndConsistent()
        {
            var failures = new List<string>();
            foreach (var (schemes, mode) in new[]
            {
                (ColorSchemeTable.DarkSchemes, "dark"),
                (ColorSchemeTable.LightSchemes, "light"),
            })
            {
                foreach (var scheme in schemes)
                {
                    var hexes = new (string What, string Value)[]
                    {
                        ("accent", scheme.AccentHex),
                        ("hover", scheme.HoverBackgroundHex),
                        ("active", scheme.ActiveBackgroundHex),
                        ("alternate", scheme.AlternateBackgroundHex),
                        ("card", scheme.CardBackgroundHex),
                        ("base surface", scheme.BaseSurfaceHex),
                        ("sidebar", scheme.SidebarHex),
                        ("header bar", scheme.HeaderBarHex),
                    };

                    foreach (var (what, value) in hexes)
                    {
                        if (!ThemeContrast.TryParseHex(value, out _, out _, out _)
                            || value.Length != 7 || value[0] != '#')
                        {
                            failures.Add($"{mode}/{scheme.Id}: {what} '{value}' is not #rrggbb");
                        }
                    }

                    // AccentRgb must agree with AccentHex, or icon tinting drifts
                    if (!ThemeContrast.TryParseHex(scheme.AccentHex, out var r, out var g, out var b)
                        || scheme.AccentRgb.R != r || scheme.AccentRgb.G != g || scheme.AccentRgb.B != b)
                    {
                        failures.Add($"{mode}/{scheme.Id}: AccentRgb {scheme.AccentRgb} != {scheme.AccentHex}");
                    }

                    // A transposed pair shows up as two roles sharing one hex
                    var surfaces = new[] { scheme.BaseSurfaceHex, scheme.SidebarHex,
                        scheme.HeaderBarHex, scheme.CardBackgroundHex };
                    if (surfaces.Distinct(StringComparer.OrdinalIgnoreCase).Count() != surfaces.Length)
                    {
                        failures.Add($"{mode}/{scheme.Id}: base/sidebar/header/card are not distinct ("
                            + string.Join(" ", surfaces) + ")");
                    }

                    var accents = new[] { scheme.AccentHex, scheme.HoverBackgroundHex, scheme.ActiveBackgroundHex };
                    if (accents.Distinct(StringComparer.OrdinalIgnoreCase).Count() != accents.Length)
                    {
                        failures.Add($"{mode}/{scheme.Id}: accent/hover/active are not distinct");
                    }

                    if (string.IsNullOrWhiteSpace(scheme.Id) || string.IsNullOrWhiteSpace(scheme.DisplayName)
                        || !File.Exists(Path.Combine(Gtk3Dir, scheme.CssFileName)))
                    {
                        failures.Add($"{mode}/{scheme.Id}: incomplete metadata");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "every scheme row must be internally consistent:\n" + string.Join("\n", failures));
        }
    }
}
