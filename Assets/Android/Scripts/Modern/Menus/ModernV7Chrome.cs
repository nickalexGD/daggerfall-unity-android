// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Shared v7 chrome: warm-obsidian palette, AA rounded rects, wax seals, keycaps, legend bar.
    /// Reference canvas 2009×1517; call with s = min(Ws/2009, Hs/1517).
    /// </summary>
    public static class ModernV7Chrome
    {
        public const float RefW = 2009f;
        public const float RefH = 1517f;

        // ── Palette (ui_design_spec_v7.md §2) ──────────────────────────────
        public static readonly Color Backdrop = Hex("11100E");
        public static readonly Color BgDeep = Backdrop;
        public static readonly Color HeaderBar = Hex("141210");
        public static readonly Color HeaderHairline = Hex("3A332A");
        public static readonly Color PanelSurface = Hex("181613");
        public static readonly Color BgPanel = PanelSurface;
        public static readonly Color CardRow = Hex("201D18");
        public static readonly Color BgCard = CardRow;
        public static readonly Color CardRowSelected = Hex("29241D");
        public static readonly Color BgCardHover = CardRowSelected;
        public static readonly Color BgInset = Hex("0C0B09");
        public static readonly Color GoldAccent = Hex("C9A455");
        public static readonly Color Gold = GoldAccent;
        public static readonly Color GoldSoft = Hex("B8975A");
        public static readonly Color GoldDim = new Color(0.788f, 0.643f, 0.333f, 0.45f);
        public static readonly Color GoldFaint = new Color(0.788f, 0.643f, 0.333f, 0.18f);
        public static readonly Color TitleGold = Hex("E3C98A");
        public static readonly Color DetailTitleGold = Hex("E8D3A0");
        public static readonly Color Hairline = Hex("342E25");
        public static readonly Color TextPrimary = Hex("EDE6D8");
        public static readonly Color TextIvory = TextPrimary;
        public static readonly Color TextCardUnselected = Hex("DDD4C4");
        public static readonly Color TextBody = Hex("E4DCCE");
        public static readonly Color TextMuted = Hex("A69B8A");
        public static readonly Color TextStone = TextMuted;
        public static readonly Color TextMeta = Hex("B9AE9C");
        public static readonly Color TextMetaDetail = Hex("BDB2A0");
        public static readonly Color TextAccepted = Hex("C9B27A");
        public static readonly Color GoldReward = Hex("DCC58C");
        public static readonly Color HazardItalic = Hex("B7AC9A");
        public static readonly Color ThreatLabel = Hex("D5DCE4");
        public static readonly Color DotSeparator = Hex("6E6353");
        public static readonly Color CalloutSurface = Hex("221E18");
        public static readonly Color LegendBar = Hex("0D0C0A");
        public static readonly Color LegendText = Hex("CFC5B3");
        public static readonly Color KeycapFill = Hex("26221C");
        public static readonly Color KeycapBorder = Hex("5A4F3E");
        public static readonly Color KeycapText = Hex("EDE6D8");
        public static readonly Color CloseFill = Hex("221E19");
        public static readonly Color CloseBorder = Hex("443C30");
        public static readonly Color ButtonPrimaryFill = Hex("3A2F1B");
        public static readonly Color ButtonPrimaryBorder = Hex("8A7239");
        public static readonly Color ButtonPrimaryText = Hex("F1DDA6");
        public static readonly Color ButtonPrimaryKeyBorder = Hex("A88A45");
        public static readonly Color ButtonSecondaryFill = Hex("1B2A2E");
        public static readonly Color ButtonSecondaryBorder = Hex("3E5A61");
        public static readonly Color ButtonSecondaryText = Hex("CFE3E6");
        public static readonly Color ButtonSecondaryKeyBorder = Hex("4F727A");
        public static readonly Color PillFill = Hex("2A2419");
        public static readonly Color PillBorder = Hex("5A4B2C");
        public static readonly Color PillText = Hex("D9C48E");
        public static readonly Color Better = Hex("6BC48A");
        public static readonly Color Worse = Hex("D97777");
        public static readonly Color FactionBody = Hex("D8CFC0");
        public static readonly Color AccentTeal = Hex("6A9E9A");
        public static readonly Color AccentDanger = Hex("B85C4A");
        public static readonly Color AccentOk = Hex("7A9E6A");
        public static readonly Color SealBronze = Hex("B08D57");
        public static readonly Color SealIron = Hex("8C8680");
        public static readonly Color SealSilver = Hex("9AA4B2");
        public static readonly Color SealGold = Hex("D4A843");
        public static readonly Color SealCrimson = Hex("B5524A");
        public static readonly Color SealParchment = Hex("C4B393");
        public static readonly Color SealFillBase = Hex("181511");
        public static readonly Color DimBackdrop = new Color(0.04f, 0.035f, 0.03f, 0.72f);

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString("#" + hex.TrimStart('#'), out Color c))
                return c;
            return Color.magenta;
        }

        public static float ScreenScale()
        {
            return UniformScale(Screen.width, Screen.height);
        }

        public static float UniformScale(float ws, float hs)
        {
            if (ws < 8f) ws = RefW;
            if (hs < 8f) hs = RefH;
            return Mathf.Min(ws / RefW, hs / RefH);
        }

        public static int HairlinePx(float s)
        {
            return Mathf.Max(1, Mathf.RoundToInt(1f * s));
        }

        public static int Scaled(float refPx, float s)
        {
            return Mathf.RoundToInt(refPx * s);
        }

        // ── Rounded rect textures (9-slice) ─────────────────────────────────
        static readonly Dictionary<string, Texture2D> roundedCache = new Dictionary<string, Texture2D>();

        public static Texture2D RoundedRect(int w, int h, int radius, Color fill, Color border, int borderPx = 1)
        {
            string key = string.Format("rr:{0}x{1}:r{2}:b{3}:{4:X8}:{5:X8}",
                w, h, radius, borderPx, ColorToU32(fill), ColorToU32(border));
            Texture2D cached;
            if (roundedCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            w = Mathf.Max(4, w);
            h = Mathf.Max(4, h);
            radius = Mathf.Clamp(radius, 0, Mathf.Min(w, h) / 2);
            borderPx = Mathf.Max(0, borderPx);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[w * h];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 fill32 = fill;
            Color32 border32 = border;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = SignedDistRounded(x + 0.5f, y + 0.5f, w, h, radius);
                    float alpha = Mathf.Clamp01(0.5f - d);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * w + x] = clear;
                        continue;
                    }

                    Color32 col = fill32;
                    if (borderPx > 0)
                    {
                        float fromOuter = -d;
                        if (fromOuter < borderPx + 0.5f)
                            col = border32;
                    }
                    col.a = (byte)Mathf.RoundToInt(col.a * alpha);
                    pixels[y * w + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            roundedCache[key] = tex;
            return tex;
        }

        /// <summary>Cleaner AA rounded fill with explicit border ring.</summary>
        public static Texture2D RoundedCard(int w, int h, int radius, Color fill, Color border, int borderPx = 1)
        {
            string key = string.Format("rc:{0}x{1}:r{2}:b{3}:{4:X8}:{5:X8}",
                w, h, radius, borderPx, ColorToU32(fill), ColorToU32(border));
            Texture2D cached;
            if (roundedCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            w = Mathf.Max(8, w);
            h = Mathf.Max(8, h);
            radius = Mathf.Clamp(radius, 0, Mathf.Min(w, h) / 2);
            borderPx = Mathf.Max(1, borderPx);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dOuter = SignedDistRounded(x + 0.5f, y + 0.5f, w, h, radius);
                    float aOuter = SmoothAA(dOuter);
                    if (aOuter <= 0.001f)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float dInner = SignedDistRounded(x + 0.5f, y + 0.5f, w, h, Mathf.Max(0, radius - borderPx));
                    float aInner = SmoothAA(dInner);
                    Color c = Color.Lerp(border, fill, aInner);
                    c.a *= aOuter;
                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            roundedCache[key] = tex;
            return tex;
        }

        public static Texture2D HorizontalRule(int w, int thickness, Color color)
        {
            string key = string.Format("hr:{0}x{1}:{2:X8}", w, thickness, ColorToU32(color));
            Texture2D cached;
            if (roundedCache.TryGetValue(key, out cached) && cached != null)
                return cached;
            w = Mathf.Max(1, w);
            thickness = Mathf.Max(1, thickness);
            var tex = new Texture2D(w, thickness, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var pixels = new Color32[w * thickness];
            Color32 c = color;
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = c;
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            roundedCache[key] = tex;
            return tex;
        }

        public static Texture2D DotTexture(int diameter, Color color)
        {
            string key = string.Format("dot:{0}:{1:X8}", diameter, ColorToU32(color));
            Texture2D cached;
            if (roundedCache.TryGetValue(key, out cached) && cached != null)
                return cached;
            diameter = Mathf.Max(3, diameter);
            var tex = new Texture2D(diameter, diameter, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[diameter * diameter];
            float cx = diameter * 0.5f;
            float r = diameter * 0.5f - 0.25f;
            for (int y = 0; y < diameter; y++)
            {
                for (int x = 0; x < diameter; x++)
                {
                    float dx = (x + 0.5f) - cx;
                    float dy = (y + 0.5f) - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(0.5f - (dist - r));
                    Color c = color;
                    c.a *= a;
                    pixels[y * diameter + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            roundedCache[key] = tex;
            return tex;
        }

        // ── Wax seal medallions (§3.3) ──────────────────────────────────────
        static readonly Dictionary<string, Texture2D> sealCache = new Dictionary<string, Texture2D>();
        static readonly Color SealBase = SealFillBase;

        /// <summary>
        /// Anti-aliased wax seal. <paramref name="tier"/> is the tier accent color;
        /// fill = 20% tier + 80% #181511; outer ring 1.5px @78%; inner ring inset 6px @43%.
        /// Texture is (D+8)×(D+8) so the 4 px pad keeps the AA fringe.
        /// </summary>
        public static Texture2D WaxSeal(int diameter, Color tier)
        {
            string key = string.Format("seal3:{0}:{1:X8}", diameter, ColorToU32(tier));
            Texture2D cached;
            if (sealCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            diameter = Mathf.Max(16, diameter);
            int pad = 4;
            int size = diameter + pad * 2;
            const int ss = 4;
            int big = size * ss;
            var hi = new Color32[big * big];
            float cx = big * 0.5f;
            float cy = big * 0.5f;
            float rOuter = (diameter * 0.5f) * ss;
            float outerStroke = 1.5f * ss;
            float innerInset = 6f * ss;
            float rInner = rOuter - innerInset;
            float innerStroke = 1f * ss;
            Color fill = Color.Lerp(SealBase, tier, 0.20f);
            Color outerRing = new Color(tier.r, tier.g, tier.b, 200f / 255f);
            Color innerRing = new Color(tier.r, tier.g, tier.b, 110f / 255f);

            for (int y = 0; y < big; y++)
            {
                for (int x = 0; x < big; x++)
                {
                    float dx = (x + 0.5f) - cx;
                    float dy = (y + 0.5f) - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float aDisk = Mathf.Clamp01(0.5f - (dist - rOuter));
                    if (aDisk <= 0.001f)
                    {
                        hi[y * big + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color c = fill;
                    float dOuterRing = Mathf.Abs(dist - rOuter) - outerStroke * 0.5f;
                    float aOuter = Mathf.Clamp01(0.5f - dOuterRing);
                    if (aOuter > 0f)
                    {
                        float k = aOuter * outerRing.a;
                        c = new Color(
                            Mathf.Lerp(c.r, tier.r, k),
                            Mathf.Lerp(c.g, tier.g, k),
                            Mathf.Lerp(c.b, tier.b, k),
                            1f);
                    }

                    if (rInner > 2f)
                    {
                        float dInnerRing = Mathf.Abs(dist - rInner) - innerStroke * 0.5f;
                        float aInner = Mathf.Clamp01(0.5f - dInnerRing);
                        if (aInner > 0f)
                        {
                            float k = aInner * innerRing.a;
                            c = new Color(
                                Mathf.Lerp(c.r, tier.r, k),
                                Mathf.Lerp(c.g, tier.g, k),
                                Mathf.Lerp(c.b, tier.b, k),
                                1f);
                        }
                    }

                    c.a *= aDisk;
                    hi[y * big + x] = c;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var lo = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int oy = 0; oy < ss; oy++)
                    {
                        for (int ox = 0; ox < ss; ox++)
                        {
                            Color32 p = hi[(y * ss + oy) * big + (x * ss + ox)];
                            r += p.r; g += p.g; b += p.b; a += p.a;
                        }
                    }
                    float n = ss * ss;
                    lo[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(r / n),
                        (byte)Mathf.RoundToInt(g / n),
                        (byte)Mathf.RoundToInt(b / n),
                        (byte)Mathf.RoundToInt(a / n));
                }
            }
            tex.SetPixels32(lo);
            tex.Apply(false, false);
            sealCache[key] = tex;
            return tex;
        }

        /// <summary>Procedural ▲ / ▼ delta marker (never font glyphs).</summary>
        public static Texture2D DeltaTriangle(int w, int h, Color color, bool up)
        {
            string key = string.Format("tri:{0}x{1}:{2}:{3:X8}", w, h, up ? "u" : "d", ColorToU32(color));
            Texture2D cached;
            if (sealCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            w = Mathf.Max(4, w);
            h = Mathf.Max(4, h);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[w * h];
            float cx = w * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Texture2D y=0 is bottom; UI quads typically sample with v=0 at bottom,
                    // so tip-at-high-y reads as ▲. Invert if captures show the opposite.
                    float fy = up ? 1f - (y + 0.5f) / h : (y + 0.5f) / h;
                    float half = Mathf.Max(0.001f, fy * (w * 0.5f));
                    float dx = Mathf.Abs((x + 0.5f) - cx);
                    float inside = half - dx;
                    float a = Mathf.Clamp01(0.5f + inside);
                    Color c = color;
                    c.a *= a;
                    pixels[y * w + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            sealCache[key] = tex;
            return tex;
        }

        public static Color SealColorForContract(ModernContractState c)
        {
            if (DynamicQuestDirector.IsNonCombatContract(c))
                return SealParchment;
            switch (DynamicQuestDirector.GetEffectiveThreatTier(c))
            {
                case 2: return SealIron;
                case 3: return SealSilver;
                case 4: return SealGold;
                case 5: return SealCrimson;
                default: return SealBronze;
            }
        }

        public static string SealGlyph(ModernContractState c)
        {
            if (DynamicQuestDirector.IsNonCombatContract(c))
                return "NC";
            switch (DynamicQuestDirector.GetEffectiveThreatTier(c))
            {
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                default: return "I";
            }
        }

        public static string ThreatWord(ModernContractState c)
        {
            if (DynamicQuestDirector.IsNonCombatContract(c))
                return "Non-Combat";
            switch (DynamicQuestDirector.GetEffectiveThreatTier(c))
            {
                case 2: return "Dangerous";
                case 3: return "Perilous";
                case 4: return "Deadly";
                case 5: return "Legendary";
                default: return "Common";
            }
        }

        public static string ThreatTierCaption(ModernContractState c)
        {
            if (DynamicQuestDirector.IsNonCombatContract(c))
                return "Tier NC";
            switch (DynamicQuestDirector.GetEffectiveThreatTier(c))
            {
                case 2: return "Tier II";
                case 3: return "Tier III";
                case 4: return "Tier IV";
                case 5: return "Tier V";
                default: return "Tier I";
            }
        }

        public static void ApplyRounded(Panel panel, int radius, Color fill, Color border, int borderPx)
        {
            if (panel == null)
                return;
            int w = Mathf.Max(8, Mathf.RoundToInt(panel.Size.x));
            int h = Mathf.Max(8, Mathf.RoundToInt(panel.Size.y));
            radius = Mathf.Max(0, radius);
            if (borderPx > 0)
                panel.BackgroundTexture = RoundedCard(w, h, radius, fill, border, borderPx);
            else
                panel.BackgroundTexture = RoundedRect(w, h, radius, fill, fill, 0);
            panel.BackgroundColor = Color.clear;
            panel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
        }

        public static float MeasureText(DaggerfallFont font, string text, float refPx, float s)
        {
            if (font == null || string.IsNullOrEmpty(text))
                return 0f;
            var probe = new TextLabel();
            probe.Font = font;
            probe.TextScale = ModernV7Fonts.ScaleFor(font, refPx, s);
            probe.Text = text;
            probe.RefreshLayout();
            return probe.TextWidth;
        }

        // ── Keycap texture ──────────────────────────────────────────────────
        public static Texture2D KeycapTexture(int w, int h, int radius)
        {
            return KeycapTexture(w, h, radius, KeycapFill, KeycapBorder);
        }

        public static Texture2D KeycapTexture(int w, int h, int radius, Color fill, Color border)
        {
            return RoundedCard(w, h, radius, fill, border, 1);
        }

        /// <summary>
        /// Builds a full-width opaque bottom legend bar (56px ref) with keycaps + labels.
        /// Items are centered as a group; labels EB Garamond Medium 21 (#CFC5B3); keycap h=30.
        /// </summary>
        public static Panel BuildLegendBar(Panel parent, float barW, float barH, float s,
            IList<LegendEntry> entries)
        {
            var bar = new Panel();
            if (parent != null)
                parent.Components.Add(bar);
            bar.Size = new Vector2(barW, barH);
            bar.BackgroundColor = LegendBar;
            var rule = new Panel();
            bar.Components.Add(rule);
            rule.Position = new Vector2(0f, 0f);
            rule.Size = new Vector2(barW, Mathf.Max(1f, Mathf.Round(1f * s)));
            rule.BackgroundColor = HeaderHairline;

            float gapItem = 64f * s;
            float keyH = 30f * s;
            float keyPad = 16f * s;
            float keyLabelGap = 12f * s;
            float labelPx = 21f;
            float midY = barH * 0.5f;
            int keyRadius = Mathf.Max(1, Mathf.RoundToInt(5f * s));

            ModernV7Fonts.Ensure();
            float totalW = 0f;
            var keyWidths = new float[entries.Count];
            var labelWidths = new float[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                LegendEntry e = entries[i];
                float keyTextW = MeasureText(ModernV7Fonts.GaramondSemiBold, e.Key, 19f, s);
                keyWidths[i] = Mathf.Max(31f * s, keyTextW + keyPad);
                labelWidths[i] = string.IsNullOrEmpty(e.Label)
                    ? 0f
                    : MeasureText(ModernV7Fonts.GaramondMedium, e.Label, labelPx, s);
                float itemW = keyWidths[i] + (labelWidths[i] > 0f ? keyLabelGap + labelWidths[i] : 0f);
                if (i > 0) totalW += gapItem;
                totalW += itemW;
            }

            // totalW uses measured label widths. A -4px bias cancels a consistent ~3–4px
            // right shift seen in real Unity captures (SDF advance vs MeasureText).
            float x = Mathf.Max(8f * s, (barW - totalW) * 0.5f - 4f * s);
            for (int i = 0; i < entries.Count; i++)
            {
                LegendEntry e = entries[i];
                if (string.IsNullOrEmpty(e.Key))
                    continue;

                float keyW = keyWidths[i];
                var keyPanel = new Panel();
                bar.Components.Add(keyPanel);
                keyPanel.Position = new Vector2(Mathf.Round(x), Mathf.Round(midY - keyH * 0.5f));
                keyPanel.Size = new Vector2(Mathf.Round(keyW), Mathf.Round(keyH));
                keyPanel.BackgroundTexture = KeycapTexture(
                    Mathf.RoundToInt(keyW), Mathf.RoundToInt(keyH), keyRadius);
                keyPanel.BackgroundColor = Color.clear;
                keyPanel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;

                var keyLbl = DaggerfallUI.AddTextLabel(ModernV7Fonts.GaramondSemiBold, Vector2.zero, e.Key, keyPanel);
                keyLbl.TextColor = KeycapText;
                keyLbl.ShadowColor = Color.clear;
                ModernV7Fonts.Apply(keyLbl, ModernV7Fonts.GaramondSemiBold, 19f, s);
                CenterLabelInBox(keyLbl, keyW, keyH);

                x += keyW + keyLabelGap;

                if (!string.IsNullOrEmpty(e.Label))
                {
                    var lbl = DaggerfallUI.AddTextLabel(ModernV7Fonts.GaramondMedium, Vector2.zero, e.Label, bar);
                    lbl.TextColor = LegendText;
                    lbl.ShadowColor = Color.clear;
                    ModernV7Fonts.Apply(lbl, ModernV7Fonts.GaramondMedium, labelPx, s);
                    // Instruction labels share the same visual centerline as the keycaps.
                    PlaceLabelCenteredAt(lbl, x + labelWidths[i] * 0.5f, midY);
                    x += labelWidths[i];
                }

                if (i < entries.Count - 1)
                    x += gapItem;
            }

            return bar;
        }

        public struct LegendEntry
        {
            public string Key;
            public string Label;
            public LegendEntry(string key, string label) { Key = key; Label = label; }
        }

        public static float ApproximateTextWidth(string text, float px)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;
            float measured = MeasureText(ModernV7Fonts.GaramondMedium, text, px, 1f);
            if (measured > 1f)
                return measured;
            return text.Length * px * 0.48f;
        }

        /// <summary>
        /// SDF TextLabel draws glyphs at (GlyphHeight + baseline) below the label top, so the
        /// bright uppercase/numeral ink already sits low inside TextHeight. Geometric centering
        /// of the TextHeight box therefore leaves ink too low; nudge Position.y upward by this
        /// fraction of TextHeight so top/bottom ink margins match within ~1–2px.
        /// (Negative = move label up.)
        /// </summary>
        public const float OpticalCenterNudgeFrac = -0.20f;

        public static float OpticalCenterNudgeY(float textHeight)
        {
            return Mathf.Max(0f, textHeight) * OpticalCenterNudgeFrac;
        }

        /// <summary>
        /// Pin Horizontal/VerticalAlignment to None and place the label so its ink is visually
        /// centered in a box of size (boxW, boxH). Call after setting Text / font / TextScale.
        /// </summary>
        public static void CenterLabelInBox(TextLabel label, float boxW, float boxH, bool opticalNudge = true)
        {
            if (label == null)
                return;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            label.RefreshLayout();
            float tw = Mathf.Max(1f, label.TextWidth);
            float th = Mathf.Max(1f, label.TextHeight);
            float nudge = opticalNudge ? OpticalCenterNudgeY(th) : 0f;
            label.Size = new Vector2(tw, th);
            label.Position = new Vector2(
                Mathf.Round((boxW - tw) * 0.5f),
                Mathf.Round((boxH - th) * 0.5f + nudge));
        }

        /// <summary>
        /// Pin alignment and place a label so its visual center sits at (centerX, centerY)
        /// inside its parent (parent-local coordinates).
        /// </summary>
        public static void PlaceLabelCenteredAt(TextLabel label, float centerX, float centerY, bool opticalNudge = true)
        {
            if (label == null)
                return;
            label.HorizontalAlignment = HorizontalAlignment.None;
            label.VerticalAlignment = VerticalAlignment.None;
            label.RefreshLayout();
            float tw = Mathf.Max(1f, label.TextWidth);
            float th = Mathf.Max(1f, label.TextHeight);
            float nudge = opticalNudge ? OpticalCenterNudgeY(th) : 0f;
            label.Size = new Vector2(tw, th);
            label.Position = new Vector2(
                Mathf.Round(centerX - tw * 0.5f),
                Mathf.Round(centerY - th * 0.5f + nudge));
        }

        static float SignedDistRounded(float px, float py, float w, float h, float r)
        {
            float bx = w * 0.5f - r;
            float by = h * 0.5f - r;
            float dx = Mathf.Abs(px - w * 0.5f) - bx;
            float dy = Mathf.Abs(py - h * 0.5f) - by;
            float ox = Mathf.Max(dx, 0f);
            float oy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }

        static float SmoothAA(float dist)
        {
            return Mathf.Clamp01(0.5f - dist);
        }

        static uint ColorToU32(Color c)
        {
            Color32 c32 = c;
            return ((uint)c32.r << 24) | ((uint)c32.g << 16) | ((uint)c32.b << 8) | c32.a;
        }
    }
}
