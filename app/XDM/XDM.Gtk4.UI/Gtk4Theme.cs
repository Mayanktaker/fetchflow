// © Mayanktaker Computers & Web Development | https://mayanktaker.com

// GTK 4 theming. GTK 3 theme files cannot be reused (measured: they fail the
// GTK 4 CSS parser), so this frontend carries its own stylesheet built from the
// same tokens documented in docs/design.md.
//
// ThemeMode is the shared, cross-frontend value (Config.cs): 0 = Light, 1 = Dark,
// 2 = Follow System. libadwaita's AdwStyleManager owns the session preference, so
// Follow System tracks GNOME/KDE live and only an explicit user choice forces a mode.
using System;
using System.IO;
using Gtk;
using XDM.Core;
using XDM.Core.UI;

namespace XDM.Gtk4UI
{
    internal static class Gtk4Theme
    {
        // Shared Config.ThemeMode codes (single source: XDM.Core/UI/ThemeModes.cs)
        public const int ModeLight = ThemeModes.Light;
        public const int ModeDark = ThemeModes.Dark;
        public const int ModeFollowSystem = ThemeModes.FollowSystem;

        // Stylesheet directory relative to the executable
        private const string ThemeDir = "theme";
        // Token-matched stylesheets per mode
        private const string DarkCss = "gtk4-dark.css";
        private const string LightCss = "gtk4-light.css";
        // Same provider priority as the GTK 3 frontend
        private const uint ProviderPriority = 800;
        // Style class that stops the title pulse when the desktop asks for less motion
        public const string ReduceMotionClass = "reduce-motion";

        // Provider currently attached to the display (removed on swap)
        private static CssProvider? currentProvider;
        // Guards against subscribing to gtk-enable-animations more than once
        private static bool motionListening;

        // libadwaita style manager driving dark/light and the session preference
        private static Adw.StyleManager? styleManager;
        // Guards against subscribing to the manager more than once
        private static bool listening;

        // Tracks the active mode so the toggle label and CSS agree
        public static bool IsDarkActive { get; private set; } = true;

        // Raw Config.ThemeMode value currently applied
        public static int ActiveMode { get; private set; } = ModeFollowSystem;

        // Desktop text scale read from GTK's font DPI: GNOME and KDE push the
        // user's text-scaling factor into gtk-xft-dpi, and the stylesheets paint
        // type in pt so GTK resolves it through that DPI. 1.0 is the 96dpi
        // baseline; exposed for diagnostics and the smoke self-test.
        internal static double TextScale { get; private set; } = 1.0;

        // Scheme index pinned by FETCHFLOW_COLOR_SCHEME for previews and screenshots
        private static int? previewScheme;

        // Applies the mode saved in configuration. FETCHFLOW_THEME_MODE=light|dark
        // and FETCHFLOW_COLOR_SCHEME=<index> override it for previews and
        // screenshots, so a run can pin one theme/scheme without touching the
        // user's settings.
        public static void ApplyFromConfig(Widget anchor)
        {
            var mode = Environment.GetEnvironmentVariable("FETCHFLOW_THEME_MODE") switch
            {
                "light" => ModeLight,
                "dark" => ModeDark,
                _ => Config.Instance.ThemeMode
            };
            previewScheme = int.TryParse(Environment.GetEnvironmentVariable("FETCHFLOW_COLOR_SCHEME"), out var pinned)
                ? pinned
                : (int?)null;
            ApplyMode(anchor, mode, persist: false);
        }

        // Applies a mode, optionally persisting it, and re-applies on system changes
        public static void ApplyMode(Widget anchor, int mode, bool persist)
        {
            ActiveMode = ThemeModes.Clamp(mode);
            if (persist)
            {
                Config.Instance.ThemeMode = ActiveMode;
                try { Config.SaveConfig(); } catch { }
            }

            var manager = EnsureStyleManager();
            // Only an explicit choice forces a scheme; Follow System leaves it to the session
            manager.ColorScheme = ActiveMode switch
            {
                ModeDark => Adw.ColorScheme.ForceDark,
                ModeLight => Adw.ColorScheme.ForceLight,
                _ => Adw.ColorScheme.Default
            };

            Apply(anchor.GetDisplay() ?? Gdk.Display.GetDefault(), manager.Dark);
            ApplyMotionPreference(anchor);
        }

        // Flips dark/light and persists the choice, which ends Follow System
        public static void Toggle(Widget anchor)
        {
            ApplyMode(anchor, IsDarkActive ? ModeLight : ModeDark, persist: true);
        }

        // Returns the style manager, subscribing to its notifications once
        private static Adw.StyleManager EnsureStyleManager()
        {
            if (styleManager == null)
            {
                styleManager = Adw.StyleManager.GetDefault();
            }
            if (!listening)
            {
                styleManager.OnNotify += OnStyleManagerNotify;
                listening = true;
            }
            return styleManager;
        }

        // Session preference changed: re-apply the stylesheet while following the system
        private static void OnStyleManagerNotify(GObject.Object sender, GObject.Object.NotifySignalArgs args)
        {
            if (ActiveMode != ModeFollowSystem)
            {
                return;
            }

            var property = args.Pspec.GetName();
            if (property != "dark" && property != "system-supports-color-schemes")
            {
                return;
            }

            var dark = ((Adw.StyleManager)sender).Dark;
            GLib.Functions.IdleAdd(0, () =>
            {
                Apply(Gdk.Display.GetDefault(), dark);
                return false;
            });
        }

        // Rewrites the scheme tokens shared with GTK 3 and WPF: the accent, the
        // readable ink for labels on it and for links, its hover, and every list
        // surface (active view, finished view, row card, hover, muted meta).
        private static string ApplyColorScheme(string css, bool dark)
        {
            try
            {
                var index = ColorSchemeTable.ClampSchemeIndex(dark, previewScheme ?? Config.Instance.ColorScheme);
                var scheme = ColorSchemeTable.GetScheme(dark, index);

                // A Plasma accent must not sit on a tinted palette (rose cards under a blue
                // accent read as a bug), so matching the desktop also neutralises surfaces
                var desktopAccent = Config.Instance.MatchSystemAccent ? ResolveDesktopAccent() : null;
                if (desktopAccent != null)
                {
                    scheme = ColorSchemeTable.GetScheme(dark, ColorSchemeTable.DefaultSchemeIndex(dark));
                }

                var accentHex = string.IsNullOrWhiteSpace(scheme.AccentHex) ? null : scheme.AccentHex;
                if (desktopAccent != null)
                {
                    accentHex = desktopAccent;
                }

                if (accentHex == null)
                {
                    return css;
                }

                css = ReplaceToken(css, "accent", accentHex);
                css = ReplaceToken(css, "accent_hover", ThemeContrast.HoverFor(accentHex));
                css = ReplaceToken(css, "accent_foreground", ThemeContrast.InkFor(accentHex));
                // Surfaces first: the link ink below is measured on them, so a scheme
                // switch must replace the stylesheet's neutral fallbacks before the
                // derivation runs (the Complete view recedes to the window tone, as
                // GTK 3 paints it; the Active view keeps the scheme's view tone).
                var (viewBg, viewFinishedBg) = ColorSchemeTable.ListSurfaces(scheme);
                css = ReplaceToken(css, "view_bg", viewBg);
                css = ReplaceToken(css, "view_finished_bg", viewFinishedBg);
                // The selected download row paints alpha(accent, 0.20) over the list
                // view, so meta ink has to clear the floor on that composite too
                var selectedBg = ThemeContrast.Composite(accentHex, 0.20, viewBg);
                css = ReplaceToken(css, "meta_text", ThemeContrast.MutedTextFor(
                    dark, viewBg, viewFinishedBg,
                    scheme.CardBackgroundHex, scheme.HoverBackgroundHex, selectedBg));
                // Links are text, not a fill: derive ink from the surfaces this
                // stylesheet controls — view, finished view, row card and hover —
                // so the accent never goes unreadable on them. Adwaita's own
                // @card surface (import/export action cards) and the alpha(@accent)
                // selection tints are not covered by these tokens (known gap).
                css = ReplaceToken(css, "link_text", ThemeContrast.LinkTextFor(
                    accentHex, dark, viewBg, viewFinishedBg,
                    scheme.CardBackgroundHex, scheme.HoverBackgroundHex));
                css = ReplaceToken(css, "row_bg", scheme.CardBackgroundHex);
                css = ReplaceToken(css, "row_hover", scheme.HoverBackgroundHex);
                return css;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GTK 4 color scheme failed: " + ex.Message);
                return css;
            }
        }

        // The session accent, or null when this is not a Plasma desktop. Read on every
        // theme swap so an accent change in System Settings is picked up on the next
        // one instead of surviving the whole run.
        private static string? ResolveDesktopAccent()
        {
            try
            {
                if (!DesktopAccent.IsPlasmaSession(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")))
                {
                    return null;
                }

                var configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                if (string.IsNullOrWhiteSpace(configHome))
                {
                    configHome = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
                }

                var path = Path.Combine(configHome!, "kdeglobals");
                return File.Exists(path) ? DesktopAccent.FromKdeGlobals(File.ReadAllText(path)) : null;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GTK 4 desktop accent unavailable: " + ex.Message);
                return null;
            }
        }

        // Rewrites one @define-color token, leaving every other token untouched
        private static string ReplaceToken(string css, string token, string value)
        {
            return System.Text.RegularExpressions.Regex.Replace(
                css, @"@define-color " + token + @" #[0-9a-fA-F]{3,8};",
                $"@define-color {token} {value};");
        }

        // Reads gtk-xft-dpi (1024ths of a dot per inch) as a scale over 96dpi,
        // falling back to 100% when GTK has no font DPI (headless/odd backend)
        internal static double ReadTextScale()
        {
            try
            {
                var dpi = Settings.GetDefault()?.GtkXftDpi ?? 0;
                return dpi > 0 ? dpi / (96.0 * 1024.0) : 1.0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GTK 4 text scale unavailable: " + ex.Message);
                return 1.0;
            }
        }

        // Applies the reduced-motion class to one window and subscribes to the
        // setting, so the pulse stops below GTK 4.21.1 where the media query is a
        // non-fatal parse error and never takes effect
        public static void ApplyMotionPreference(Widget window)
        {
            SetMotionClass(window, !AnimationsEnabled);
            EnsureMotionListener();
        }

        // True unless the user (or desktop) turned GTK animations off
        private static bool AnimationsEnabled => Settings.GetDefault()?.GtkEnableAnimations ?? true;

        // Adds or removes the reduced-motion class on one window
        private static void SetMotionClass(Widget window, bool reduce)
        {
            if (reduce)
            {
                window.AddCssClass(ReduceMotionClass);
            }
            else
            {
                window.RemoveCssClass(ReduceMotionClass);
            }
        }

        // Subscribes once so toggling gtk-enable-animations re-applies the class live
        private static void EnsureMotionListener()
        {
            if (motionListening)
            {
                return;
            }
            var settings = Settings.GetDefault();
            if (settings == null)
            {
                return;
            }
            settings.OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() == "gtk-enable-animations")
                {
                    ApplyMotionToToplevels();
                }
            };
            motionListening = true;
        }

        // Re-applies the preference to every open toplevel window
        private static void ApplyMotionToToplevels()
        {
            var reduce = !AnimationsEnabled;
            using var toplevels = Window.GetToplevels();
            var count = toplevels.GetNItems();
            for (uint i = 0; i < count; i++)
            {
                if (toplevels.GetObject(i) is Widget window)
                {
                    SetMotionClass(window, reduce);
                }
            }
        }

        // Loads the mode's stylesheet and swaps the display provider
        private static void Apply(Gdk.Display? display, bool dark)
        {
            IsDarkActive = dark;
            TextScale = ReadTextScale();
            if (Math.Abs(TextScale - 1.0) > 0.005)
            {
                Console.WriteLine($"GTK 4 text scale {TextScale:0.00}x (type follows it)");
            }
            if (display == null)
            {
                return;
            }

            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ThemeDir,
                dark ? DarkCss : LightCss);
            if (!File.Exists(path))
            {
                Console.Error.WriteLine("GTK 4 theme not found: " + path);
                return;
            }

            try
            {
                // Load first, then swap: a failed load keeps the previous theme
                var provider = CssProvider.New();
                var css = ApplyColorScheme(File.ReadAllText(path), dark);
                // Length is a BYTE count: non-ASCII (—, ·) in comments would truncate
                provider.LoadFromData(css, System.Text.Encoding.UTF8.GetByteCount(css));

                if (currentProvider != null)
                {
                    StyleContext.RemoveProviderForDisplay(display, currentProvider);
                }
                StyleContext.AddProviderForDisplay(display, provider, ProviderPriority);
                currentProvider = provider;

                // The GTK theme NAME is still never touched: AdwStyleManager only switches
                // the color scheme, so a Plasma (Breeze) or Cinnamon (Mint-Y) user keeps
                // their system theme — see FF-UI-001 in docs/audit/ui-ux-findings.md.
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GTK 4 theme swap failed: " + ex.Message);
            }
        }
    }
}
