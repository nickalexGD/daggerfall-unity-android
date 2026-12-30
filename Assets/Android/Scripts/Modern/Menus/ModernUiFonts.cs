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
    /// Medieval-fantasy font pairing for v5 minimalistic menus.
    /// Headers: Kingthings Petrock. Body: IM Fell French Canon Bold.
    /// Loaded as dynamic SDF via TextMeshPro so text stays sharp at full native resolution.
    /// Falls back to <see cref="DaggerfallUI.DefaultFont"/> if Resources.Load fails.
    /// </summary>
    public static class ModernUiFonts
    {
        const string HeaderResourcesPath = "Fonts/TESFonts/Kingthings Petrock";
        const string BodyResourcesPath = "Fonts/Other/im-fell-french-canon.bold";

        static DaggerfallFont headerFont;
        static DaggerfallFont bodyFont;
        static bool headerResolved;
        static bool bodyResolved;

        /// <summary>Headers, titles, section headings, wax-seal titles.</summary>
        public static DaggerfallFont Header
        {
            get
            {
                if (!headerResolved)
                {
                    headerResolved = true;
                    headerFont = LoadTtfAsDaggerfallFont(HeaderResourcesPath);
                    if (headerFont == null)
                        Debug.LogWarning("[ModernUiFonts] Failed to load header font at Resources/" + HeaderResourcesPath);
                }
                return headerFont ?? DaggerfallUI.DefaultFont;
            }
        }

        /// <summary>Body, descriptions, list items, stats, faction impact.</summary>
        public static DaggerfallFont Body
        {
            get
            {
                if (!bodyResolved)
                {
                    bodyResolved = true;
                    bodyFont = LoadTtfAsDaggerfallFont(BodyResourcesPath);
                    if (bodyFont == null)
                        Debug.LogWarning("[ModernUiFonts] Failed to load body font at Resources/" + BodyResourcesPath);
                }
                return bodyFont ?? DaggerfallUI.DefaultFont;
            }
        }

        public static void ApplyHeader(TextLabel label)
        {
            if (label == null)
                return;
            label.Font = Header;
        }

        public static void ApplyBody(TextLabel label)
        {
            if (label == null)
                return;
            label.Font = Body;
        }

        public static void ApplyHeader(Button button)
        {
            if (button == null || button.Label == null)
                return;
            button.Label.Font = Header;
        }

        public static void ApplyBody(Button button)
        {
            if (button == null || button.Label == null)
                return;
            button.Label.Font = Body;
        }

        static DaggerfallFont LoadTtfAsDaggerfallFont(string resourcesPath)
        {
            try
            {
                Font unityFont = Resources.Load<Font>(resourcesPath);
                if (unityFont == null)
                    return null;

                // Keep classic FONT0003 glyph metrics / classic atlas as non-SDF fallback,
                // then replace the SDF layer with a dynamic atlas built from the TTF.
                var dfFont = new DaggerfallFont(DaggerfallFont.FontName.FONT0003);

                TMP_FontAsset tmp = TMP_FontAsset.CreateFontAsset(
                    unityFont,
                    45,
                    6,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    4096,
                    4096,
                    AtlasPopulationMode.Dynamic);
                if (tmp == null)
                    return null;

                SeedAsciiCharacters(tmp);
                dfFont.UseSDFFontAsset(tmp);

                // Classic FONT0003 FixedHeight is ~8px. Dynamic TMP atlases sample at
                // ~45pt, and GetSDFGlyphScalingRatio = GlyphHeight/pointSize would then
                // render Fold comfort TextScale (~3× at LocalScale 1) at ~40% of the
                // classic bitmap size — unreadable at arm's length on Z Fold 8.
                // Raise GlyphHeight so SDF TextScale 1 ≈ classic GlyphHeight screen
                // pixels when LocalScale is 1 (modern chrome disables NativePanel).
                float pointSize = tmp.faceInfo.pointSize > 1f ? tmp.faceInfo.pointSize : 45f;
                // ~0.48× pointSize (~22 at 45pt) lands Fold comfort TextScale near arm's-length
                // body ~24–30px / titles ~50px without the old 7.5× NativePanel blow-up.
                dfFont.GlyphHeight = Mathf.Clamp(Mathf.RoundToInt(pointSize * 0.48f), 18, 24);
                return dfFont;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[ModernUiFonts] Exception loading '" + resourcesPath + "': " + ex.Message);
                return null;
            }
        }

        static void SeedAsciiCharacters(TMP_FontAsset tmp)
        {
            if (tmp == null)
                return;

            var unicodes = new List<uint>(96);
            for (uint c = 32; c < 127; c++)
                unicodes.Add(c);

            // Common punctuation / Latin-1 accents used in quest copy.
            uint[] extras =
            {
                0x00A0, 0x00B0, 0x00B7, 0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026,
            };
            for (int i = 0; i < extras.Length; i++)
                unicodes.Add(extras[i]);

            try
            {
                tmp.TryAddCharacters(unicodes.ToArray());
            }
            catch
            {
                // Dynamic atlas may refuse some glyphs; remaining chars fall back to '?' via DFU.
            }
        }
    }
}
