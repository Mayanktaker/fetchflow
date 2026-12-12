// © Mayanktaker Computers & Web Development | https://mayanktaker.com
// Guards the WPF skin against type drift (D9): dialog FontSize literals had
// reached 18/20/26px against a 11..17px TypeScale, and the PasswordBox style
// still named Verdana, while the design contract is "system font only".
//
// The two families the skin may name are documented in docs/design.md:
// Consolas for checksum/code output (Windows has no generic monospace alias)
// and Segoe UI Symbol for the import/export arrow glyphs. Everything else is
// the system UI face.
//
// WPF does not build on Linux, so this is a static guard over the shipped
// XAML; the Windows CI job (xdm-wpf-build.yml) is the build gate.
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
    public class WpfTypeScaleTests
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

        private static string WpfDir => Path.Combine(Root, "app", "XDM", "XDM.Wpf.UI");
        private static string DesignDoc => Path.Combine(Root, "docs", "design.md");

        // Retired markup in comments must not fail (or satisfy) the guard
        private static string StripComments(string xaml) =>
            Regex.Replace(xaml, @"<!--.*?-->", "", RegexOptions.Singleline);

        // Font families the skin may name: the system UI face plus the two
        // documented exceptions (monospace hashes, symbol glyphs)
        private static readonly HashSet<string> AllowedFamilies =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Segoe UI", "Segoe UI Symbol", "Consolas",
            };

        // Every XAML file the guard owns, theme dictionaries included
        private static IEnumerable<string> XamlFiles() =>
            Directory.GetFiles(WpfDir, "*.xaml", SearchOption.AllDirectories)
                .Where(file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                    && !file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));

        // A declaration's numeric value, or NaN when it is not a plain number
        private static double Number(string value)
        {
            return double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture,
                out var parsed)
                ? parsed
                : double.NaN;
        }

        // Every FontSize assignment: the attribute form (including the
        // TextBlock.FontSize owner-qualified form) and the Setter form
        private static IEnumerable<Match> FontSizes(string xaml)
        {
            var stripped = StripComments(xaml);
            foreach (Match match in Regex.Matches(stripped, @"FontSize\s*=\s*""([^""]+)"""))
            {
                yield return match;
            }
            foreach (Match match in Regex.Matches(stripped,
                @"Property=""FontSize""\s+Value=""([^""]+)"""))
            {
                yield return match;
            }
        }

        // Every FontFamily assignment, attribute and Setter forms alike
        private static IEnumerable<Match> FontFamilies(string xaml)
        {
            var stripped = StripComments(xaml);
            foreach (Match match in Regex.Matches(stripped, @"FontFamily\s*=\s*""([^""]+)"""))
            {
                yield return match;
            }
            foreach (Match match in Regex.Matches(stripped,
                @"Property=""FontFamily""\s+Value=""([^""]+)"""))
            {
                yield return match;
            }
        }

        // D9: every WPF type literal must come from the shared TypeScale, so a
        // dialog cannot paint 18/20/26px headings the other frontends reject
        [TestMethod]
        public void EveryWpfFontSize_IsOnTheSharedTypeScale()
        {
            var type = new HashSet<int>(DesignTokens.TypeScale);
            var failures = new List<string>();
            var seen = 0;

            foreach (var file in XamlFiles())
            {
                var name = Path.GetFileName(file);
                foreach (var match in FontSizes(File.ReadAllText(file)))
                {
                    seen++;
                    var value = match.Groups[1].Value;
                    var size = Number(value);
                    if (double.IsNaN(size))
                    {
                        failures.Add($"{name}: FontSize=\"{value}\" is not a numeric "
                            + "TypeScale value");
                    }
                    else if (size != Math.Round(size) || !type.Contains((int)size))
                    {
                        failures.Add($"{name}: FontSize=\"{value}\" is not on the type "
                            + "scale (" + string.Join(", ", DesignTokens.TypeScale) + ")");
                    }
                }
            }

            Assert.IsTrue(seen > 0, "No WPF FontSize values were found; the guard would be inert");
            Assert.AreEqual(0, failures.Count,
                "WPF type must come from DesignTokens.TypeScale:\n"
                + string.Join("\n", failures));
        }

        // "System font only": no Verdana or another family may creep back in
        [TestMethod]
        public void EveryWpfFontFamily_IsTheSystemFaceOrADocumentedException()
        {
            var failures = new List<string>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in XamlFiles())
            {
                var name = Path.GetFileName(file);
                foreach (var match in FontFamilies(File.ReadAllText(file)))
                {
                    var family = match.Groups[1].Value.Trim();
                    used.Add(family);
                    if (!AllowedFamilies.Contains(family))
                    {
                        failures.Add($"{name}: FontFamily=\"{family}\" is not the "
                            + "system face or a documented exception");
                    }
                }
            }

            Assert.AreEqual(0, failures.Count,
                "WPF text must use the system font, or a documented exception:\n"
                + string.Join("\n", failures));

            // The exceptions are only acceptable because design.md names them
            var doc = File.ReadAllText(DesignDoc);
            foreach (var exception in new[] { "Consolas", "Segoe UI Symbol" })
            {
                Assert.IsTrue(used.Contains(exception),
                    $"The guard expected the documented exception '{exception}' to be in use");
                Assert.IsTrue(doc.Contains(exception, StringComparison.Ordinal),
                    $"docs/design.md must document the WPF font exception '{exception}'");
            }
        }
    }
}
