// © Mayanktaker Computers & Web Development | https://mayanktaker.com
// Guards the WPF skin's toolbar ink, the category rail and the button focus affordance.
//
// What went wrong and is pinned here:
//  - the light skin painted enabled toolbar labels/icons in #828282 on the
//    #F3F3F3 window surface, 3.46:1 — below the 4.5:1 floor every other
//    frontend already meets,
//  - the light skin painted a dark #24292E category rail inside the light
//    window and white labels on its pale selected row, so the rail ignored the
//    scheme and its selected label measured 1.2:1,
//  - the implicit Button style set FocusVisualStyle to {x:Null} while its own
//    ButtonFocusVisual sat unused, so keyboard focus showed only as a 1px
//    border tint and the focus ring never appeared.
//
// The floor is ThemeContrast.MinControlContrast (WCAG AA body text). WPF does
// not build on Linux, so these are static guards over the shipped XAML; the
// Windows CI job (xdm-wpf-build.yml) is the build gate.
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
    public class WpfThemeContrastTests
    {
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

        private static string ThemeDir => Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI", "Themes");
        private static string ButtonStylesFile =>
            Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI", "Resources", "ButtonStyles.xaml");
        // The window-local implicit Button style that shadows the app-wide chrome
        private static string MainWindowXaml =>
            Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI", "MainWindow", "MainWindow.xaml");
        // The scheme layer that recolors the category rail at runtime
        private static string ThemeManagerSource =>
            Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI", "Utils", "WpfThemeManager.cs");
        private static string BrushMapperSource =>
            Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI", "Utils", "SchemeBrushMapper.cs");
        private static string ListViewStylesFile =>
            Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI", "Resources", "ListViewStyles.xaml");
        private static string Page4File =>
            Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI", "Dialogs", "ChromeIntegrator", "Page4.xaml");

        // The system window surface key the light/dark skins override
        private const string WindowBrushKey = "{x:Static SystemColors.WindowBrushKey }";

        // One SolidColorBrush declaration's colour, or null when the key is absent
        private static string BrushColor(string xaml, string key)
        {
            var match = Regex.Match(xaml,
                @"<SolidColorBrush\s+x:Key=""" + Regex.Escape(key) + @"""\s+Color=""([^""]+)""");
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        // WPF named colours the skins actually use, mapped to hex
        private static readonly Dictionary<string, string> NamedColors =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["White"] = "#ffffff",
                ["Black"] = "#000000",
                ["DodgerBlue"] = "#1e90ff",
                ["DarkGray"] = "#a9a9a9",
                ["Gray"] = "#808080",
                ["DimGray"] = "#696969",
                ["Silver"] = "#c0c0c0",
            };

        // A hex colour or a known named colour, so every declared brush resolves
        private static string Resolve(string value)
        {
            if (value == null)
            {
                return null;
            }
            if (value.StartsWith("#", StringComparison.Ordinal))
            {
                return value;
            }
            return NamedColors.TryGetValue(value, out var hex) ? hex : null;
        }

        // Every toolbar label surface: the window plus the tool button's own states
        private static readonly string[] ToolLabelSurfaces =
        {
            WindowBrushKey, "ToolButtonMouseOverBackcolor", "ToolButtonMousePressedBackcolor",
        };

        // Enabled toolbar labels and icons sit on the window surface, so they
        // carry the same 4.5:1 body-text floor as the GTK and extension skins
        [TestMethod]
        public void EveryWpfTheme_ToolbarLabelClearsTheContrastFloor()
        {
            var failures = new List<string>();
            foreach (var file in Directory.GetFiles(ThemeDir, "*Theme.xaml"))
            {
                var name = Path.GetFileName(file);
                var xaml = File.ReadAllText(file);
                var ink = Resolve(BrushColor(xaml, "ToolButtonForecolor"));
                Assert.IsNotNull(ink, $"{name}: ToolButtonForecolor is not a resolvable colour");

                foreach (var surfaceKey in ToolLabelSurfaces)
                {
                    var surface = Resolve(BrushColor(xaml, surfaceKey));
                    if (surface == null)
                    {
                        failures.Add($"{name}: {surfaceKey} is not a resolvable colour");
                        continue;
                    }
                    if (!ThemeContrast.TryContrast(ink, surface, out var ratio)
                        || ratio < ThemeContrast.MinControlContrast)
                    {
                        failures.Add($"{name}: ToolButtonForecolor {ink} on {surface} is "
                            + $"{ratio:0.00}:1 (< {ThemeContrast.MinControlContrast:0.0})");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "toolbar labels and icons must stay readable on every surface they sit on:\n"
                + string.Join("\n", failures));
        }

        // Implicit (unkeyed) Button styles inside one file, so a window-local
        // style that shadows the app-wide chrome cannot silently drop the ring
        private static IEnumerable<string> ImplicitButtonStyleBodies(string xaml)
        {
            foreach (Match open in Regex.Matches(xaml, @"<Style\b[^>]*>", RegexOptions.Singleline))
            {
                var tag = open.Value;
                if (Regex.IsMatch(tag, @"x:Key\s*="))
                {
                    continue;
                }
                var target = Regex.Match(tag, @"TargetType=""([^""]+)""").Groups[1].Value;
                if (!Regex.IsMatch(target, @"(^|\W)Button$"))
                {
                    continue;
                }
                var end = xaml.IndexOf("</Style>", open.Index, StringComparison.Ordinal);
                yield return end < 0
                    ? xaml.Substring(open.Index)
                    : xaml.Substring(open.Index, end - open.Index);
            }
        }

        // First length of a Thickness value ("2" or "2,2"), NaN when unparseable
        private static double FirstLength(string value)
        {
            var parts = value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 && double.TryParse(parts[0],
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var length)
                ? length
                : double.NaN;
        }

        // One setter's numeric value inside an implicit Button style body
        private static double? SetterLength(string body, string property)
        {
            var match = Regex.Match(body,
                @"<Setter\s+Property=""" + property + @"""\s+Value=""([^""]+)""");
            return match.Success && double.TryParse(match.Groups[1].Value.Trim(),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value)
                ? value
                : (double?)null;
        }

        // D8: every implicit Button style that declares a size must offer a 24px
        // minimum target, including the window-local style that shadows the app-wide
        // chrome in MainWindow.xaml
        [TestMethod]
        public void WpfButtons_MeetTheTargetFloor()
        {
            const double TargetFloor = 24;
            var wpfDir = Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI");
            var themeDir = ThemeDir;
            var failures = new List<string>();
            var styledFiles = new HashSet<string>(StringComparer.Ordinal);

            foreach (var file in Directory.GetFiles(wpfDir, "*.xaml", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetDirectoryName(file), themeDir, StringComparison.Ordinal))
                {
                    continue;
                }
                var name = Path.Combine(Path.GetFileName(Path.GetDirectoryName(file)),
                    Path.GetFileName(file));
                foreach (var body in ImplicitButtonStyleBodies(File.ReadAllText(file)))
                {
                    var width = SetterLength(body, "MinWidth");
                    var height = SetterLength(body, "MinHeight");
                    if (width == null && height == null)
                    {
                        // Caption-button overrides set only a template, not a floor
                        continue;
                    }
                    styledFiles.Add(file);
                    if (!(width >= TargetFloor))
                    {
                        failures.Add($"{name}: MinWidth is {(width?.ToString() ?? "unset")}, "
                            + $"not >= {TargetFloor}");
                    }
                    if (!(height >= TargetFloor))
                    {
                        failures.Add($"{name}: MinHeight is {(height?.ToString() ?? "unset")}, "
                            + $"not >= {TargetFloor}");
                    }
                }
            }

            foreach (var file in new[] { ButtonStylesFile, MainWindowXaml })
            {
                if (!styledFiles.Contains(file))
                {
                    failures.Add(Path.GetFileName(file)
                        + ": no implicit Button style declares the target floor");
                }
            }

            Assert.AreEqual(0, failures.Count,
                "every WPF button must meet the 24px target floor:\n"
                + string.Join("\n", failures));
        }

        // D11: the category rail is a scheme surface and its labels must clear the
        // body-text floor on every scheme tone. The rail used to be a dark slab
        // (#24292E/#2E3338) inside the light window, painted #808080 normal labels
        // (3.34:1) and white selected labels on the pale selected row (1.2:1).
        [TestMethod]
        public void WpfCategoryRail_FollowsTheSchemeAndStaysReadable()
        {
            var failures = new List<string>();

            // The rail keys must exist in both skins and take their colour from the scheme
            foreach (var file in Directory.GetFiles(ThemeDir, "*Theme.xaml"))
            {
                var name = Path.GetFileName(file);
                var xaml = File.ReadAllText(file);
                foreach (var key in new[] { "CategoryListBackground", "CategoryMouseOverBackground" })
                {
                    if (Resolve(BrushColor(xaml, key)) == null)
                    {
                        failures.Add($"{name}: {key} is not a resolvable colour");
                    }
                }
            }

            var manager = File.ReadAllText(ThemeManagerSource);
            if (!Regex.IsMatch(manager,
                    @"targets\[""CategoryListBackground""\]\s*=\s*SchemeBrushMapper\.ParseColor\(scheme\.SidebarHex\)"))
            {
                failures.Add("WpfThemeManager: CategoryListBackground is not taken from SidebarHex");
            }
            if (!Regex.IsMatch(manager,
                    @"targets\[""CategoryMouseOverBackground""\]\s*=\s*targets\[""RowHoverBrush""\]"))
            {
                failures.Add("WpfThemeManager: CategoryMouseOverBackground is not taken from RowHoverBrush");
            }

            // Ink is static per skin, so it must read on every surface that skin's
            // schemes can paint: the rail, the selected row and the hovered row
            foreach (var name in new[] { "DarkTheme.xaml", "LightTheme.xaml" })
            {
                var xaml = File.ReadAllText(Path.Combine(ThemeDir, name));
                var isDark = name.StartsWith("Dark", StringComparison.Ordinal);
                var normal = Resolve(BrushColor(xaml, "CategoryForegroundNormal"));
                var selected = Resolve(BrushColor(xaml, "CategoryForegroundSelected"));
                Assert.IsNotNull(normal, $"{name}: CategoryForegroundNormal is not a resolvable colour");
                Assert.IsNotNull(selected, $"{name}: CategoryForegroundSelected is not a resolvable colour");

                foreach (var scheme in isDark ? ColorSchemeTable.DarkSchemes : ColorSchemeTable.LightSchemes)
                {
                    var pairs = new[]
                    {
                        ("normal ink", normal, scheme.SidebarHex),
                        ("selected ink", selected, scheme.ActiveBackgroundHex),
                        ("hover ink", selected, scheme.HoverBackgroundHex),
                    };
                    foreach (var pair in pairs)
                    {
                        if (!ThemeContrast.TryContrast(pair.Item2, pair.Item3, out var ratio)
                            || ratio < ThemeContrast.MinControlContrast)
                        {
                            failures.Add($"{name}: {pair.Item1} {pair.Item2} on {scheme.DisplayName} "
                                + $"{pair.Item3} is {ratio:0.00}:1 "
                                + $"(< {ThemeContrast.MinControlContrast:0.0})");
                        }
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "the category rail must follow the scheme and keep its labels readable:\n"
                + string.Join("\n", failures));
        }

        // The implicit Button style must hand keyboard focus a visible ring
        // instead of suppressing it, and the ring must clear the 3:1 non-text
        // floor on the surface it is actually drawn on
        [TestMethod]
        public void WpfButtons_ShowAVisibleKeyboardFocusVisual()
        {
            var wpfDir = Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI");
            var themeDir = ThemeDir;
            var failures = new List<string>();

            // A window or dialog style that sets {x:Null} wins over the app-wide chrome
            foreach (var file in Directory.GetFiles(wpfDir, "*.xaml", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetDirectoryName(file), themeDir, StringComparison.Ordinal))
                {
                    continue;
                }
                var name = Path.Combine(Path.GetFileName(Path.GetDirectoryName(file)), Path.GetFileName(file));
                foreach (var body in ImplicitButtonStyleBodies(File.ReadAllText(file)))
                {
                    var setter = Regex.Match(body,
                        @"<Setter\s+Property=""FocusVisualStyle""\s+Value=""([^""]+)""");
                    if (setter.Success && setter.Groups[1].Value.Contains("x:Null", StringComparison.Ordinal))
                    {
                        failures.Add($"{name}: the implicit Button style suppresses the focus visual");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "buttons must show a keyboard focus ring:\n" + string.Join("\n", failures));

            // The app-wide chrome is the one that must supply the ring
            var xaml = File.ReadAllText(ButtonStylesFile);
            var buttonStyle = ImplicitButtonStyleBodies(xaml).FirstOrDefault();
            Assert.IsNotNull(buttonStyle, "ButtonStyles.xaml: implicit Button style is missing");

            var focusSetter = Regex.Match(buttonStyle,
                @"<Setter\s+Property=""FocusVisualStyle""\s+Value=""([^""]+)""");
            Assert.IsTrue(focusSetter.Success,
                "the implicit Button style must set FocusVisualStyle");

            var referenced = Regex.Match(focusSetter.Groups[1].Value, @"\{StaticResource\s+([\w]+)\}");
            Assert.IsTrue(referenced.Success,
                "FocusVisualStyle must resolve the shared focus style by key");
            var key = referenced.Groups[1].Value;

            // The shared style itself must draw a ring, not just exist
            var focusStyle = Regex.Match(xaml,
                @"<Style\s+x:Key=""" + Regex.Escape(key) + @"""[^>]*>(.*?)</Style>",
                RegexOptions.Singleline);
            Assert.IsTrue(focusStyle.Success, $"focus style '{key}' is not declared");
            var rectangle = Regex.Match(focusStyle.Groups[1].Value, @"<Rectangle\b[^>]*/?>");
            Assert.IsTrue(rectangle.Success, $"focus style '{key}' draws no rectangle");

            var thickness = Regex.Match(rectangle.Value, @"StrokeThickness=""([0-9.]+)""");
            Assert.IsTrue(thickness.Success, $"focus style '{key}' sets no StrokeThickness");
            Assert.IsTrue(double.TryParse(thickness.Groups[1].Value,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var width) && width >= 1,
                $"focus style '{key}' draws a ring thinner than 1px");

            // An inset keeps the ring a distinct outline instead of overlapping the
            // template's own focused border
            var margin = Regex.Match(rectangle.Value, @"Margin=""([^""]+)""");
            var ringProblems = new List<string>();
            if (!margin.Success || !(FirstLength(margin.Groups[1].Value) > 0))
            {
                ringProblems.Add($"focus style '{key}' must inset its rectangle inside the control bounds");
            }

            // One ring colour per theme, so the two skins keep their own contrast
            var stroke = Regex.Match(rectangle.Value,
                @"Stroke=""\{DynamicResource\s+([\w]+)\}""");
            Assert.IsTrue(stroke.Success,
                $"focus style '{key}' must take its stroke from a theme brush, not a fixed colour");
            var strokeKey = stroke.Groups[1].Value;

            foreach (var file in Directory.GetFiles(themeDir, "*Theme.xaml"))
            {
                var name = Path.GetFileName(file);
                var theme = File.ReadAllText(file);
                var ring = Resolve(BrushColor(theme, strokeKey));
                var fill = Resolve(BrushColor(theme, "ButtonBackcolor"));
                var window = Resolve(BrushColor(theme, WindowBrushKey));
                Assert.IsNotNull(ring, $"{name}: focus stroke brush '{strokeKey}' is not declared");
                Assert.IsNotNull(fill, $"{name}: ButtonBackcolor is not declared");
                Assert.IsNotNull(window, $"{name}: the window surface is not declared");

                // The ring sits just outside the control's border, on the window surface
                if (!ThemeContrast.TryContrast(ring, window, out var ratio)
                    || ratio < ThemeContrast.MinNonTextContrast)
                {
                    ringProblems.Add($"{name}: focus ring {ring} on window {window} is "
                        + $"{ratio:0.00}:1 (< {ThemeContrast.MinNonTextContrast:0.0})");
                }

                Assert.IsFalse(string.Equals(fill, ring, StringComparison.OrdinalIgnoreCase),
                    $"{name}: focus ring colour matches the button fill, so focus is invisible");
            }

            Assert.AreEqual(0, ringProblems.Count,
                "a focus ring must be inset and clear the 3:1 non-text floor:\n"
                + string.Join("\n", ringProblems));
        }

        // The selected download row is an ActiveBackgroundHex tint, not the solid
        // accent, so it must use the selected-row ink: the accent ink measured
        // 1.40-1.65:1 on all seven dark tints after the 4.5 floor raise
        [TestMethod]
        public void WpfSelectedDownloadRows_UseSchemeReadableInk()
        {
            var failures = new List<string>();

            // The selected trigger must not paint the accent fill's ink on the tint
            var styles = File.ReadAllText(ListViewStylesFile);
            var selected = Regex.Match(styles,
                @"<Trigger\s+Property=""IsSelected""[^>]*>(.*?)</Trigger>", RegexOptions.Singleline);
            Assert.IsTrue(selected.Success, "ListViewStyles.xaml: no IsSelected trigger");
            if (!Regex.IsMatch(selected.Groups[1].Value,
                    @"<Setter\s+Property=""Foreground""\s+Value=""\{DynamicResource\s+ListViewSelectedForecolor\}"""))
            {
                failures.Add("ListViewStyles: the selected row does not use ListViewSelectedForecolor");
            }
            if (Regex.IsMatch(selected.Groups[1].Value,
                    @"<Setter\s+Property=""Foreground""\s+Value=""\{DynamicResource\s+AccentForegroundBrush\}"""))
            {
                failures.Add("ListViewStyles: the selected row still reuses AccentForegroundBrush");
            }

            // ...and the key must be recolored from the tint through the scheme layer
            if (!File.ReadAllText(BrushMapperSource)
                    .Contains("\"ListViewSelectedForecolor\"", StringComparison.Ordinal))
            {
                failures.Add("SchemeBrushMapper: ListViewSelectedForecolor is not a scheme override key");
            }
            var manager = File.ReadAllText(ThemeManagerSource);
            if (!Regex.IsMatch(manager,
                    @"targets\[""ListViewSelectedForecolor""\]\s*=\s*SchemeBrushMapper\.ParseColor\(\s*"
                    + @"ThemeContrast\.InkFor\(scheme\.ActiveBackgroundHex\)\)"))
            {
                failures.Add("WpfThemeManager: selected-row ink is not derived from ActiveBackgroundHex");
            }

            // Static skin fallbacks and the runtime derivation must both clear the floor
            // on every scheme the skin can show
            foreach (var name in new[] { "DarkTheme.xaml", "LightTheme.xaml" })
            {
                var xaml = File.ReadAllText(Path.Combine(ThemeDir, name));
                var isDark = name.StartsWith("Dark", StringComparison.Ordinal);
                var staticInk = Resolve(BrushColor(xaml, "ListViewSelectedForecolor"));
                Assert.IsNotNull(staticInk, $"{name}: ListViewSelectedForecolor is not declared");

                foreach (var scheme in isDark ? ColorSchemeTable.DarkSchemes : ColorSchemeTable.LightSchemes)
                {
                    var derived = ThemeContrast.InkFor(scheme.ActiveBackgroundHex);
                    foreach (var (what, ink) in new[]
                             { ("static", staticInk), ("derived", derived) })
                    {
                        if (!ThemeContrast.TryContrast(ink, scheme.ActiveBackgroundHex, out var ratio)
                            || ratio < ThemeContrast.MinControlContrast)
                        {
                            failures.Add($"{name}: {what} selected ink {ink} on {scheme.DisplayName} "
                                + $"{scheme.ActiveBackgroundHex} is {ratio:0.00}:1 "
                                + $"(< {ThemeContrast.MinControlContrast:0.0})");
                        }
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "the selected download row must keep its labels readable on the scheme tint:\n"
                + string.Join("\n", failures));
        }

        // Page4 painted success/failure text in DodgerBlue (2.94:1) and RosyBrown
        // (2.54:1) on the window, below the 4.5:1 floor Task 9 applied to the skins
        [TestMethod]
        public void WpfDialogStatusText_UsesReadableThemeBrushes()
        {
            var xaml = File.ReadAllText(Page4File);
            var failures = new List<string>();
            var lines = new[]
            {
                ("MsgSuccess", "SuccessForecolor"),
                ("MsgFail", "FailureForecolor"),
            };

            foreach (var (name, key) in lines)
            {
                var block = Regex.Match(xaml,
                    @"<TextBlock\b[^>]*Name=""" + name + @"""[^>]*/>").Value;
                Assert.IsTrue(block.Length > 0, $"Page4.xaml: {name} TextBlock is missing");
                if (!Regex.IsMatch(block, @"Foreground=""\{DynamicResource\s+" + key + @"\}"""))
                {
                    failures.Add($"Page4: {name} does not use the {key} theme brush");
                }
                // A named or literal colour wins over the theme and cannot follow the skin
                if (Regex.IsMatch(block, @"Foreground=""(?!#|\{)"))
                {
                    failures.Add($"Page4: {name} still paints a fixed foreground colour");
                }
            }

            // Both status brushes must read on the window surface of their own skin
            foreach (var name in new[] { "DarkTheme.xaml", "LightTheme.xaml" })
            {
                var theme = File.ReadAllText(Path.Combine(ThemeDir, name));
                var window = Resolve(BrushColor(theme, WindowBrushKey));
                Assert.IsNotNull(window, $"{name}: the window surface is not declared");
                foreach (var (_, key) in lines)
                {
                    var ink = Resolve(BrushColor(theme, key));
                    if (ink == null)
                    {
                        failures.Add($"{name}: {key} is not a declared colour");
                        continue;
                    }
                    if (!ThemeContrast.TryContrast(ink, window, out var ratio)
                        || ratio < ThemeContrast.MinControlContrast)
                    {
                        failures.Add($"{name}: {key} {ink} on window {window} is "
                            + $"{ratio:0.00}:1 (< {ThemeContrast.MinControlContrast:0.0})");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "dialog status text must stay readable in both skins:\n"
                + string.Join("\n", failures));
        }
    }
}
