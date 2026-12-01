using System;
using UnityEngine;

// Cross-platform safe font loader and metric normalizer for macOS, Windows, and CrossOver/Wine.
// Avoids Unity's CreateDynamicFontFromOSFont blank-text bug on Windows/Wine bottles where
// requested OS fonts (like DIN Condensed / Avenir Next / Arial) are missing or return empty glyphs,
// and normalizes font sizes when falling back from condensed macOS fonts to standard-width LegacyRuntime.ttf.
public static class PulseFonts
{
    private static Font cachedUiFont;
    private static Font cachedDisplayFont;
    private static bool uiFontIsNative;
    private static bool displayFontIsCondensed;

    public static bool IsCondensedDisplayFont
    {
        get
        {
            if (cachedDisplayFont == null) GetDisplayFont();
            return displayFontIsCondensed;
        }
    }

    public static Font GetUiFont()
    {
        if (cachedUiFont != null) return cachedUiFont;
        cachedUiFont = LoadSafeFont("Fonts/PulseUI", new[] { "Avenir Next", "Helvetica Neue" }, 22, out uiFontIsNative, out _);
        return cachedUiFont;
    }

    public static Font GetDisplayFont()
    {
        if (cachedDisplayFont != null) return cachedDisplayFont;
        cachedDisplayFont = LoadSafeFont("Fonts/PulseDisplay", new[] { "DIN Condensed", "Avenir Next Condensed", "Futura", "Helvetica Neue" }, 44, out _, out displayFontIsCondensed);
        return cachedDisplayFont;
    }

    // Normalizes font size across OSes so wider proportional fallback fonts (LegacyRuntime.ttf / Liberation Sans)
    // match the visual footprint of condensed/tight macOS fonts (DIN Condensed / Avenir Next) without overflowing containers.
    public static int GetAdjustedSize(int baseSize, bool isDisplay)
    {
        if (cachedUiFont == null) GetUiFont();
        if (cachedDisplayFont == null) GetDisplayFont();

        if (isDisplay)
        {
            if (displayFontIsCondensed) return baseSize;
            return Mathf.Max(9, Mathf.RoundToInt(baseSize * 0.78f));
        }

        if (uiFontIsNative) return baseSize;
        return Mathf.Max(8, Mathf.RoundToInt(baseSize * 0.90f));
    }

    static Font LoadSafeFont(string resourcePath, string[] macOsCandidates, int size, out bool loadedNative, out bool loadedCondensed)
    {
        loadedNative = false;
        loadedCondensed = false;

        // 1. Optional custom bundled TTF in Assets/Resources/Fonts/ (works on every OS)
        Font bundled = Resources.Load<Font>(resourcePath);
        if (bundled != null)
        {
            loadedNative = true;
            loadedCondensed = resourcePath.IndexOf("Display", StringComparison.OrdinalIgnoreCase) >= 0;
            return bundled;
        }

        // 2. Only use OS dynamic fonts on macOS (where DIN Condensed / Avenir Next are guaranteed)
        //    and verify the font is actually installed and produces valid glyphs.
        //    On Windows / CrossOver / Wine / Linux, always use Unity's embedded LegacyRuntime.ttf
        //    (Liberation Sans) so text NEVER renders blank.
        bool isMac = Application.platform == RuntimePlatform.OSXEditor
                  || Application.platform == RuntimePlatform.OSXPlayer;
        if (isMac)
        {
            string[] installed = Font.GetOSInstalledFontNames();
            if (installed != null && installed.Length > 0)
            {
                foreach (string candidate in macOsCandidates)
                {
                    if (!Array.Exists(installed, n => string.Equals(n, candidate, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    Font f = Font.CreateDynamicFontFromOSFont(candidate, size);
                    if (f != null)
                    {
                        f.RequestCharactersInTexture("PULSE 0123456789", size, FontStyle.Bold);
                        if (f.HasCharacter('P') && f.HasCharacter('0'))
                        {
                            loadedNative = true;
                            loadedCondensed = candidate.IndexOf("Condensed", StringComparison.OrdinalIgnoreCase) >= 0;
                            return f;
                        }
                    }
                }
            }
        }

        // 3. Guaranteed built-in fallback embedded inside every Unity standalone build
        Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (builtin != null) return builtin;
        return Resources.GetBuiltinResource<Font>("Arial.ttf");
    }
}
