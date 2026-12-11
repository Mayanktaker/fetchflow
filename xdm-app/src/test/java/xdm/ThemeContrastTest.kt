package xdm

import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import kotlin.math.pow

/** Pins the audit contrast floors: every shipped text pair meets 4.5:1 in both tones. */
class ThemeContrastTest {
    private fun props(name: String): Map<String, String> =
        requireNotNull(javaClass.getResourceAsStream("/xdm/app/themes/$name")) { "missing theme $name" }
            .bufferedReader().readLines()
            .filter { it.contains("=") && !it.startsWith("#") }
            .associate { it.substringBefore("=").trim() to it.substringAfter("=").trim() }

    private fun luminance(hex: String): Double {
        fun channel(v: Int): Double {
            val c = v / 255.0
            return if (c <= 0.03928) c / 12.92 else ((c + 0.055) / 1.055).pow(2.4)
        }
        val r = hex.substring(1, 3).toInt(16); val g = hex.substring(3, 5).toInt(16); val b = hex.substring(5, 7).toInt(16)
        return 0.2126 * channel(r) + 0.7152 * channel(g) + 0.0722 * channel(b)
    }

    private fun ratio(fg: String, bg: String): Double {
        val (lo, hi) = listOf(luminance(fg), luminance(bg)).sorted()
        return (hi + 0.05) / (lo + 0.05)
    }

    private fun assertFloor(theme: Map<String, String>, fgKey: String, bgKey: String) {
        val fg = theme.getValue(fgKey); val bg = theme.getValue(bgKey)
        val r = ratio(fg, bg)
        assertTrue(r >= 4.5, "$fgKey $fg on $bgKey $bg = ${"%.2f".format(r)}:1, expected >= 4.50:1")
    }

    @Test
    fun lightSectionAndDisabledMeetFloor() {
        val light = props("FlatMacLightLaf.properties")
        assertFloor(light, "XDM.sidebar.sectionForeground", "@background")
        assertFloor(light, "@disabledForeground", "@background")
        assertFloor(light, "TextField.placeholderForeground", "@componentBackground")
    }

    @Test
    fun darkSectionAndDisabledMeetFloor() {
        val dark = props("FlatMacDarkLaf.properties")
        assertFloor(dark, "XDM.sidebar.sectionForeground", "@background")
        assertFloor(dark, "Button.disabledText", "Button.disabledBackground")
    }
}
