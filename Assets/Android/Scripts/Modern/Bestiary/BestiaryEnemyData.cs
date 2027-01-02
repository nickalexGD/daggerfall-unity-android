// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Bestiary eligibility, portrait loading, and search helpers.
    /// Verified against MobileEnemy (DaggerfallUnityStructs): only MinMetalToHit / MaleTexture /
    /// FemaleTexture exist on the struct — elemental immunities live on DFCareer (MONSTER.BSA / CLASS*.CFG),
    /// not as NoDamageFrom* fields on MobileEnemy.
    /// </summary>
    public static class BestiaryEnemyData
    {
        static readonly Dictionary<MobileTypes, Texture2D> portraitCache = new Dictionary<MobileTypes, Texture2D>();
        static readonly HashSet<MobileTypes> portraitAttempted = new HashSet<MobileTypes>();

        /// <summary>
        /// True when this foe belongs in the Bestiary: weapon-material gate above Iron,
        /// or any non-normal tolerance (Immune / Resistant / LowTolerance / CriticalWeakness).
        /// Plain foes with none of those stay out. Legacy name kept for API compatibility.
        /// </summary>
        public static bool HasSpecialImmunityOrResistance(MobileTypes type)
        {
            return IsBestiaryEligible(type);
        }

        /// <summary>
        /// Listing eligibility: any real MobileEnemy definition except None / invalid horse.
        /// Special immunities/resistances still drive toast / immunity-pill emphasis via HasTrueImmunity.
        /// </summary>
        public static bool IsBestiaryEligible(MobileTypes type)
        {
            if (type == MobileTypes.None || type == MobileTypes.Horse_Invalid)
                return false;

            MobileEnemy enemy;
            return EnemyBasics.GetEnemy(type, out enemy);
        }

        /// <summary>
        /// True immunity only: material gate above Iron, or any DFCareer.Tolerance.Immune.
        /// Used to decide whether first Bestiary add shows a HUD toast.
        /// </summary>
        public static bool HasTrueImmunity(MobileTypes type)
        {
            if (type == MobileTypes.None || type == MobileTypes.Horse_Invalid)
                return false;

            MobileEnemy enemy;
            if (!EnemyBasics.GetEnemy(type, out enemy))
                return false;

            if (enemy.MinMetalToHit > WeaponMaterialTypes.Iron)
                return true;

            DFCareer career = BestiaryData.TryGetCareer(type);
            if (career == null)
                return false;

            return IsTrueImmune(career.Fire)
                || IsTrueImmune(career.Frost)
                || IsTrueImmune(career.Shock)
                || IsTrueImmune(career.Poison)
                || IsTrueImmune(career.Magic)
                || IsTrueImmune(career.Paralysis)
                || IsTrueImmune(career.Disease);
        }

        static bool IsTrueImmune(DFCareer.Tolerance tolerance)
        {
            return tolerance == DFCareer.Tolerance.Immune;
        }

        /// <summary>Any non-normal tolerance that qualifies a foe for the Field Guide.</summary>
        static bool IsListedTolerance(DFCareer.Tolerance tolerance)
        {
            return tolerance == DFCareer.Tolerance.Immune
                || tolerance == DFCareer.Tolerance.Resistant
                || tolerance == DFCareer.Tolerance.LowTolerance
                || tolerance == DFCareer.Tolerance.CriticalWeakness;
        }

        /// <summary>Search helper — any listed tolerance (immune / resist / weakness).</summary>
        static bool IsSpecialTolerance(DFCareer.Tolerance tolerance)
        {
            return IsListedTolerance(tolerance);
        }

        /// <summary>
        /// Loads front-facing DFU sprite via TextureReader.GetTexture2D(archive, 0, 0, 0).
        /// Uses MaleTexture, falling back to FemaleTexture when MaleTexture &lt;= 0. Cached per type.
        /// </summary>
        public static Texture2D GetPortrait(MobileTypes type)
        {
            Texture2D cached;
            if (portraitCache.TryGetValue(type, out cached))
                return cached;
            if (portraitAttempted.Contains(type))
                return null;

            portraitAttempted.Add(type);
            Texture2D tex = null;
            try
            {
                MobileEnemy enemy;
                if (!EnemyBasics.GetEnemy(type, out enemy))
                {
                    portraitCache[type] = null;
                    return null;
                }

                int archive = enemy.MaleTexture;
                if (archive <= 0)
                    archive = enemy.FemaleTexture;
                if (archive <= 0)
                {
                    portraitCache[type] = null;
                    return null;
                }

                DaggerfallUnity dfu = DaggerfallUnity.Instance;
                if (dfu == null || dfu.MaterialReader == null || dfu.MaterialReader.TextureReader == null)
                {
                    // Not ready yet — allow a later retry.
                    portraitAttempted.Remove(type);
                    return null;
                }

                if (NeedsPortraitFraming(type))
                {
                    GetTextureSettings settings = new GetTextureSettings();
                    settings.archive = archive;
                    settings.stayReadable = true;
                    tex = FramePortrait(dfu.MaterialReader.TextureReader.GetTexture2D(settings).albedoMap);
                }
                else
                {
                    tex = dfu.MaterialReader.TextureReader.GetTexture2D(archive, 0, 0, 0);
                }
                if (tex != null)
                    tex.filterMode = FilterMode.Point;
            }
            catch (Exception)
            {
                tex = null;
            }

            portraitCache[type] = tex;
            return tex;
        }

        // Widest framed portrait, as width / height. Wider sprites lose their wing tips instead of their size.
        const float MaxFramedPortraitAspect = 1.25f;

        /// <summary>
        /// Imp and Giant Bat are small bodies inside wide, mostly empty wing frames, so scaling the whole
        /// frame to fit leaves them tiny beside foes like Archer or Rat.
        /// </summary>
        static bool NeedsPortraitFraming(MobileTypes type)
        {
            return type == MobileTypes.Imp || type == MobileTypes.GiantBat;
        }

        /// <summary>Crop to the visible pixels, then to a portrait-friendly aspect centred on the body.</summary>
        static Texture2D FramePortrait(Texture2D source)
        {
            // Replacement textures from mods may not be readable — show those unframed.
            if (source == null || !source.isReadable)
                return source;

            Color32[] pixels = source.GetPixels32();
            int w = source.width;
            int h = source.height;
            int xMin = w, xMax = -1, yMin = h, yMax = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (pixels[y * w + x].a < 128)
                        continue;
                    xMin = Mathf.Min(xMin, x);
                    xMax = Mathf.Max(xMax, x);
                    yMin = Mathf.Min(yMin, y);
                    yMax = Mathf.Max(yMax, y);
                }
            }
            if (xMax < 0)
                return source;

            int cropH = yMax - yMin + 1;
            int cropW = xMax - xMin + 1;
            int maxW = Mathf.Max(1, Mathf.RoundToInt(cropH * MaxFramedPortraitAspect));
            if (cropW > maxW)
            {
                xMin += (cropW - maxW) / 2;
                cropW = maxW;
            }

            Texture2D framed = new Texture2D(cropW, cropH, TextureFormat.ARGB32, false);
            framed.SetPixels(source.GetPixels(xMin, yMin, cropW, cropH));
            framed.Apply(false, true);
            UnityEngine.Object.Destroy(source);
            return framed;
        }

        /// <summary>
        /// Live search: matches display name or material/weakness keywords (silver, fire, magic, …).
        /// </summary>
        public static bool MatchesSearch(MobileTypes type, string query)
        {
            if (string.IsNullOrEmpty(query))
                return true;

            string q = query.Trim().ToLowerInvariant();
            if (q.Length == 0)
                return true;

            string name = BestiaryData.GetDisplayName(type);
            if (!string.IsNullOrEmpty(name) && name.ToLowerInvariant().Contains(q))
                return true;

            string tier = BestiaryData.GetWeaponTierLabel(type);
            if (!string.IsNullOrEmpty(tier) && tier.ToLowerInvariant().Contains(q))
                return true;

            WeaponMaterialTypes metal = BestiaryData.GetMinMetal(type);
            if (metal.ToString().ToLowerInvariant().Contains(q))
                return true;

            // Keyword aliases for weapon tiers / elements.
            if (KeywordHitsMetal(q, metal))
                return true;

            List<string> immunes = BestiaryData.GetImmunityLabels(type);
            List<string> resists = BestiaryData.GetResistanceLabels(type);
            List<string> weaks = BestiaryData.GetWeaknessLabels(type);
            if (LabelListContains(immunes, q) || LabelListContains(resists, q) || LabelListContains(weaks, q))
                return true;

            if (KeywordHitsElement(q, type))
                return true;

            return false;
        }

        static bool LabelListContains(List<string> labels, string q)
        {
            for (int i = 0; i < labels.Count; i++)
            {
                if (labels[i] != null && labels[i].ToLowerInvariant().Contains(q))
                    return true;
            }
            return false;
        }

        static bool KeywordHitsMetal(string q, WeaponMaterialTypes metal)
        {
            // Map common search terms onto the creature's required weapon tier.
            if (q == "any" || q == "iron")
                return metal == WeaponMaterialTypes.None || metal == WeaponMaterialTypes.Iron;
            if (q == "steel")
                return metal == WeaponMaterialTypes.Steel;
            if (q == "silver")
                return metal == WeaponMaterialTypes.Silver;
            if (q == "elven")
                return metal == WeaponMaterialTypes.Elven;
            if (q == "dwarven")
                return metal == WeaponMaterialTypes.Dwarven;
            if (q == "mithril")
                return metal == WeaponMaterialTypes.Mithril;
            if (q == "adamantium" || q == "adamant")
                return metal == WeaponMaterialTypes.Adamantium;
            if (q == "ebony")
                return metal == WeaponMaterialTypes.Ebony;
            if (q == "orcish")
                return metal == WeaponMaterialTypes.Orcish;
            if (q == "daedric")
                return metal == WeaponMaterialTypes.Daedric;
            return false;
        }

        static bool KeywordHitsElement(string q, MobileTypes type)
        {
            DFCareer career = BestiaryData.TryGetCareer(type);
            if (career == null)
                return false;

            if (q == "fire" && IsSpecialTolerance(career.Fire)) return true;
            if ((q == "frost" || q == "cold" || q == "ice") && IsSpecialTolerance(career.Frost)) return true;
            if ((q == "shock" || q == "lightning") && IsSpecialTolerance(career.Shock)) return true;
            if ((q == "poison" || q == "disease") &&
                (IsSpecialTolerance(career.Poison) || IsSpecialTolerance(career.Disease))) return true;
            if (q == "magic" && IsSpecialTolerance(career.Magic)) return true;
            if ((q == "paralysis" || q == "paralyze") && IsSpecialTolerance(career.Paralysis)) return true;
            if (q == "immune" || q == "immunity")
            {
                return IsSpecialTolerance(career.Fire) || IsSpecialTolerance(career.Frost)
                    || IsSpecialTolerance(career.Shock) || IsSpecialTolerance(career.Poison)
                    || IsSpecialTolerance(career.Magic) || IsSpecialTolerance(career.Paralysis)
                    || IsSpecialTolerance(career.Disease);
            }
            return false;
        }
    }
}
