// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using TMPro;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// v7 UI fonts — Cinzel Medium (titles) + EB Garamond (body).
    /// Loaded from Resources/Fonts/V7. GlyphHeight equals TMP pointSize so
    /// TextScale = targetPx / GlyphHeight yields exact reference-pixel em sizes
    /// when LocalScale ≈ 1 (NativePanel disabled). Never falls back to Petrock/IM Fell.
    /// </summary>
    public static class ModernV7Fonts
    {
        public const int AtlasPointSize = 64;

        const string CinzelPath = "Fonts/V7/Cinzel-Medium";
        const string GaramondRegularPath = "Fonts/V7/EBGaramond-Regular";
        const string GaramondMediumPath = "Fonts/V7/EBGaramond-Medium";
        const string GaramondSemiBoldPath = "Fonts/V7/EBGaramond-SemiBold";
        const string GaramondItalicPath = "Fonts/V7/EBGaramond-Italic";

        static DaggerfallFont cinzel;
        static DaggerfallFont garamondRegular;
        static DaggerfallFont garamondMedium;
        static DaggerfallFont garamondSemiBold;
        static DaggerfallFont garamondItalic;
        static bool resolved;
        static readonly List<string> loadLog = new List<string>();

        public static DaggerfallFont CinzelMedium { get { Ensure(); return cinzel ?? Fallback; } }
        public static DaggerfallFont GaramondRegular { get { Ensure(); return garamondRegular ?? Fallback; } }
        public static DaggerfallFont GaramondMedium { get { Ensure(); return garamondMedium ?? Fallback; } }
        public static DaggerfallFont GaramondSemiBold { get { Ensure(); return garamondSemiBold ?? Fallback; } }
        public static DaggerfallFont GaramondItalic { get { Ensure(); return garamondItalic ?? Fallback; } }

        static DaggerfallFont Fallback
        {
            get { return DaggerfallUI.DefaultFont; }
        }

        public static string[] LoadedFontNames
        {
            get
            {
                Ensure();
                return loadLog.ToArray();
            }
        }

        public static void Ensure()
        {
            if (resolved)
                return;
            resolved = true;
            loadLog.Clear();

            cinzel = Load(CinzelPath, "Cinzel-Medium");
            garamondRegular = Load(GaramondRegularPath, "EBGaramond-Regular");
            garamondMedium = Load(GaramondMediumPath, "EBGaramond-Medium");
            garamondSemiBold = Load(GaramondSemiBoldPath, "EBGaramond-SemiBold");
            garamondItalic = Load(GaramondItalicPath, "EBGaramond-Italic");

            // Cross-fallback within the V7 set only — never Petrock / IM Fell.
            if (garamondMedium == null) garamondMedium = garamondRegular ?? garamondSemiBold;
            if (garamondSemiBold == null) garamondSemiBold = garamondMedium ?? garamondRegular;
            if (garamondRegular == null) garamondRegular = garamondMedium ?? garamondSemiBold;
            if (garamondItalic == null) garamondItalic = garamondRegular;
            if (cinzel == null) cinzel = garamondSemiBold;
        }

        /// <summary>TextScale that renders <paramref name="refPx"/> reference pixels at LocalScale 1, scaled by s.</summary>
        public static float ScaleFor(DaggerfallFont font, float refPx, float s = 1f)
        {
            if (font == null || font.GlyphHeight < 1)
                return Mathf.Max(0.25f, refPx * s / 22f);
            return Mathf.Max(0.15f, (refPx * s) / font.GlyphHeight);
        }

        public static void Apply(TextLabel label, DaggerfallFont font, float refPx, float s = 1f)
        {
            if (label == null)
                return;
            label.Font = font ?? Fallback;
            label.TextScale = ScaleFor(label.Font, refPx, s);
            label.ShadowColor = Color.clear;
        }

        public static void Apply(Button button, DaggerfallFont font, float refPx, float s = 1f)
        {
            if (button == null || button.Label == null)
                return;
            Apply(button.Label, font, refPx, s);
        }

        static DaggerfallFont Load(string resourcesPath, string displayName)
        {
            try
            {
                Font unityFont = Resources.Load<Font>(resourcesPath);
                if (unityFont == null)
                {
                    Debug.LogError("[ModernV7Fonts] Missing Resources/" + resourcesPath);
                    loadLog.Add(displayName + ":MISSING");
                    return null;
                }

                var dfFont = new DaggerfallFont(DaggerfallFont.FontName.FONT0003);
                TMP_FontAsset tmp = TMP_FontAsset.CreateFontAsset(
                    unityFont,
                    AtlasPointSize,
                    6,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    4096,
                    4096,
                    AtlasPopulationMode.Dynamic);
                if (tmp == null)
                {
                    loadLog.Add(displayName + ":TMP_FAIL");
                    return null;
                }

                SeedAscii(tmp);
                dfFont.UseSDFFontAsset(tmp);
                float pointSize = tmp.faceInfo.pointSize > 1f ? tmp.faceInfo.pointSize : AtlasPointSize;
                // GlyphHeight == pointSize ⇒ TextScale = px/pointSize ⇒ exact em pixels at LocalScale 1.
                dfFont.GlyphHeight = Mathf.RoundToInt(pointSize);
                loadLog.Add(displayName + ":ok pt=" + pointSize.ToString("0") + " gh=" + dfFont.GlyphHeight);
                return dfFont;
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[ModernV7Fonts] " + resourcesPath + ": " + ex.Message);
                loadLog.Add(displayName + ":EX " + ex.GetType().Name);
                return null;
            }
        }

        static void SeedAscii(TMP_FontAsset tmp)
        {
            if (tmp == null)
                return;
            var unicodes = new List<uint>(128);
            for (uint c = 32; c < 127; c++)
                unicodes.Add(c);
            uint[] extras =
            {
                0x00A0, 0x00B0, 0x00B7, 0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D,
                0x2022, 0x2026, 0x00B7, 0x00B6, 0x00D7, 0x2212,
            };
            for (int i = 0; i < extras.Length; i++)
                unicodes.Add(extras[i]);
            try { tmp.TryAddCharacters(unicodes.ToArray()); }
            catch { /* ignore */ }
        }
    }
}
