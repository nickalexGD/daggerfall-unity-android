// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Five civic / shadow social groups used by the non-binary standing system.
    /// Maps 1:1 onto <see cref="FactionFile.SocialGroups"/> Commoners..Underworld.
    /// </summary>
    public enum ModernFactionGroup
    {
        Commonfolk = 0,
        Merchants = 1,
        Scholars = 2,
        Nobility = 3,
        Underworld = 4,
    }

    /// <summary>
    /// Authored per-choice faction tradeoffs. When <see cref="IsSet"/> is false,
    /// Apply falls back to the scalar <c>RepDelta</c> mapper.
    /// </summary>
    public struct FactionRepProfile
    {
        public int Commonfolk;
        public int Merchants;
        public int Nobility;
        public int Scholars;
        public int Underworld;
        public bool IsBayWide;
        public bool IsSet;

        public bool HasAnyDelta
        {
            get
            {
                return Commonfolk != 0 || Merchants != 0 || Nobility != 0
                    || Scholars != 0 || Underworld != 0;
            }
        }

        public int Get(ModernFactionGroup group)
        {
            switch (group)
            {
                case ModernFactionGroup.Commonfolk: return Commonfolk;
                case ModernFactionGroup.Merchants: return Merchants;
                case ModernFactionGroup.Scholars: return Scholars;
                case ModernFactionGroup.Nobility: return Nobility;
                case ModernFactionGroup.Underworld: return Underworld;
                default: return 0;
            }
        }
    }

    /// <summary>
    /// Per-region (or bay-wide) standing snapshot. JsonUtility-safe; older saves omit the list.
    /// </summary>
    [Serializable]
    public class RegionFactionEntry
    {
        public int RegionIndex = -1;
        public int Commonfolk;
        public int Merchants;
        public int Nobility;
        public int Scholars;
        public int Underworld;

        public int Get(ModernFactionGroup group)
        {
            switch (group)
            {
                case ModernFactionGroup.Commonfolk: return Commonfolk;
                case ModernFactionGroup.Merchants: return Merchants;
                case ModernFactionGroup.Scholars: return Scholars;
                case ModernFactionGroup.Nobility: return Nobility;
                case ModernFactionGroup.Underworld: return Underworld;
                default: return 0;
            }
        }

        public void Set(ModernFactionGroup group, int value)
        {
            value = ModernFactionStanding.ClampStanding(value);
            switch (group)
            {
                case ModernFactionGroup.Commonfolk: Commonfolk = value; break;
                case ModernFactionGroup.Merchants: Merchants = value; break;
                case ModernFactionGroup.Scholars: Scholars = value; break;
                case ModernFactionGroup.Nobility: Nobility = value; break;
                case ModernFactionGroup.Underworld: Underworld = value; break;
            }
        }

        public void Add(ModernFactionGroup group, int delta)
        {
            if (delta == 0)
                return;
            Set(group, Get(group) + delta);
        }
    }

    /// <summary>
    /// Non-binary regional standing: local + bay-wide ripple, tier titles, and perk helpers.
    /// Persistence lives on <see cref="ModernQuestSaveBlob"/>.
    /// </summary>
    public static class ModernFactionStanding
    {
        public const int MinStanding = -100;
        public const int MaxStanding = 100;

        public static int ClampStanding(int value)
        {
            if (value > MaxStanding) return MaxStanding;
            if (value < MinStanding) return MinStanding;
            return value;
        }

        public static FactionFile.SocialGroups ToSocialGroup(ModernFactionGroup group)
        {
            switch (group)
            {
                case ModernFactionGroup.Commonfolk: return FactionFile.SocialGroups.Commoners;
                case ModernFactionGroup.Merchants: return FactionFile.SocialGroups.Merchants;
                case ModernFactionGroup.Scholars: return FactionFile.SocialGroups.Scholars;
                case ModernFactionGroup.Nobility: return FactionFile.SocialGroups.Nobility;
                case ModernFactionGroup.Underworld: return FactionFile.SocialGroups.Underworld;
                default: return FactionFile.SocialGroups.Commoners;
            }
        }

        public static ModernFactionGroup FromSocialGroup(FactionFile.SocialGroups social)
        {
            switch (social)
            {
                case FactionFile.SocialGroups.Merchants: return ModernFactionGroup.Merchants;
                case FactionFile.SocialGroups.Scholars: return ModernFactionGroup.Scholars;
                case FactionFile.SocialGroups.Nobility: return ModernFactionGroup.Nobility;
                case FactionFile.SocialGroups.Underworld: return ModernFactionGroup.Underworld;
                case FactionFile.SocialGroups.GuildMembers: return ModernFactionGroup.Scholars;
                default: return ModernFactionGroup.Commonfolk;
            }
        }

        public static string GroupDisplayName(ModernFactionGroup group)
        {
            switch (group)
            {
                case ModernFactionGroup.Commonfolk: return "Commonfolk";
                case ModernFactionGroup.Merchants: return "Merchants";
                case ModernFactionGroup.Scholars: return "Scholars & Temples";
                case ModernFactionGroup.Nobility: return "Nobility";
                case ModernFactionGroup.Underworld: return "Underworld";
                default: return "Faction";
            }
        }

        /// <summary>Factory for authored choice tradeoffs. Sets <see cref="FactionRepProfile.IsSet"/>.</summary>
        public static FactionRepProfile Profile(int c, int m, int n, int s, int u, bool bayWide = false)
        {
            return new FactionRepProfile
            {
                Commonfolk = c,
                Merchants = m,
                Nobility = n,
                Scholars = s,
                Underworld = u,
                IsBayWide = bayWide,
                IsSet = true,
            };
        }

        /// <summary>
        /// Fallback mapper for Medium / Small quests (and DragonParley bargain_lie) when
        /// FactionDeltas is unset: positive RepDelta → Commonfolk +delta, Nobility +delta/2;
        /// negative → Underworld +abs, Commonfolk −abs/2, Nobility −abs/2.
        /// </summary>
        public static FactionRepProfile FromLegacyRepDelta(int repDelta, bool bayWide = false)
        {
            if (repDelta == 0)
            {
                return new FactionRepProfile { IsSet = false, IsBayWide = bayWide };
            }

            if (repDelta > 0)
            {
                return new FactionRepProfile
                {
                    Commonfolk = repDelta,
                    Nobility = repDelta / 2,
                    IsBayWide = bayWide,
                    IsSet = true,
                };
            }

            int abs = -repDelta;
            return new FactionRepProfile
            {
                Underworld = abs,
                Commonfolk = -(abs / 2),
                Nobility = -(abs / 2),
                IsBayWide = bayWide,
                IsSet = true,
            };
        }

        public static FactionRepProfile ResolveChoiceProfile(ModernQuestChoice choice)
        {
            if (choice.FactionDeltas.IsSet)
                return choice.FactionDeltas;
            return FromLegacyRepDelta(choice.RepDelta, choice.FactionDeltas.IsBayWide);
        }

        static ModernQuestSaveBlob GetBlob()
        {
            if (ModernQuestStateStore.Instance == null)
                return null;
            ModernQuestSaveBlob blob = ModernQuestStateStore.Instance.Data;
            if (blob == null)
                return null;
            if (blob.RegionFactionStandings == null)
                blob.RegionFactionStandings = new List<RegionFactionEntry>();
            if (blob.BayWideStanding == null)
                blob.BayWideStanding = new RegionFactionEntry { RegionIndex = -1 };
            return blob;
        }

        public static int GetCurrentRegionIndex()
        {
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                    return GameManager.Instance.PlayerGPS.CurrentRegionIndex;
            }
            catch { /* GPS unavailable */ }
            return -1;
        }

        public static RegionFactionEntry GetOrCreateRegionEntry(int regionIndex)
        {
            ModernQuestSaveBlob blob = GetBlob();
            if (blob == null)
                return new RegionFactionEntry { RegionIndex = regionIndex };

            for (int i = 0; i < blob.RegionFactionStandings.Count; i++)
            {
                RegionFactionEntry e = blob.RegionFactionStandings[i];
                if (e != null && e.RegionIndex == regionIndex)
                    return e;
            }

            var created = new RegionFactionEntry { RegionIndex = regionIndex };
            blob.RegionFactionStandings.Add(created);
            return created;
        }

        public static RegionFactionEntry GetBayWideEntry()
        {
            ModernQuestSaveBlob blob = GetBlob();
            if (blob == null)
                return new RegionFactionEntry { RegionIndex = -1 };
            return blob.BayWideStanding;
        }

        /// <summary>Effective standing = Clamp(local + Round(bayWide * 0.5), -100, 100).</summary>
        public static int GetEffectiveStanding(ModernFactionGroup group, int regionIndex = -1)
        {
            if (regionIndex < 0)
                regionIndex = GetCurrentRegionIndex();
            RegionFactionEntry local = GetOrCreateRegionEntry(regionIndex);
            RegionFactionEntry bay = GetBayWideEntry();
            int raw = local.Get(group) + Mathf.RoundToInt(bay.Get(group) * 0.5f);
            return ClampStanding(raw);
        }

        public static int GetRegionalLegalRep(int regionIndex = -1)
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                    return 0;
                if (regionIndex < 0)
                    regionIndex = GetCurrentRegionIndex();
                PlayerEntity pe = GameManager.Instance.PlayerEntity;
                if (pe.RegionData != null && regionIndex >= 0 && regionIndex < pe.RegionData.Length)
                    return pe.RegionData[regionIndex].LegalRep;
            }
            catch { /* region data unavailable */ }
            return 0;
        }

        /// <summary>Weighted average of positive civic standings (Commonfolk, Merchants, Nobility, Scholars).</summary>
        public static int GetRegionalRenownScore(int regionIndex = -1)
        {
            int c = Mathf.Max(0, GetEffectiveStanding(ModernFactionGroup.Commonfolk, regionIndex));
            int m = Mathf.Max(0, GetEffectiveStanding(ModernFactionGroup.Merchants, regionIndex));
            int n = Mathf.Max(0, GetEffectiveStanding(ModernFactionGroup.Nobility, regionIndex));
            int s = Mathf.Max(0, GetEffectiveStanding(ModernFactionGroup.Scholars, regionIndex));
            return Mathf.Clamp(Mathf.RoundToInt((c + m + n + s) / 4f), 0, 100);
        }

        public static string GetRegionalRenownTitle(int regionIndex = -1)
        {
            int score = GetRegionalRenownScore(regionIndex);
            if (score >= 80) return "Legend of the Realm";
            if (score >= 50) return "Regional Champion";
            if (score >= 25) return "Trusted Blade";
            if (score >= 10) return "Known Hand";
            return "Stranger";
        }

        /// <summary>Infamy = Max(Underworld, Max(0, -LegalRep)).</summary>
        public static int GetRegionalInfamyScore(int regionIndex = -1)
        {
            int underworld = GetEffectiveStanding(ModernFactionGroup.Underworld, regionIndex);
            int legal = GetRegionalLegalRep(regionIndex);
            return Mathf.Clamp(Mathf.Max(underworld, Mathf.Max(0, -legal)), 0, 100);
        }

        public static string GetRegionalInfamyTitle(int regionIndex = -1)
        {
            int score = GetRegionalInfamyScore(regionIndex);
            if (score < 10) return string.Empty;
            if (score >= 80) return "Scourge of the Bay";
            if (score >= 50) return "Feared";
            if (score >= 25) return "Notorious";
            return "Whispered Name";
        }

        public static string GetFactionTierTitle(ModernFactionGroup group, int standing)
        {
            switch (group)
            {
                case ModernFactionGroup.Commonfolk:
                    if (standing <= -10) return "Reviled";
                    if (standing <= 9) return "Unknown";
                    if (standing <= 24) return "Local Friend";
                    if (standing <= 49) return "People's Shield";
                    if (standing <= 79) return "Hero of the Streets";
                    return "Folk Legend";

                case ModernFactionGroup.Merchants:
                    if (standing <= -10) return "Blacklisted";
                    if (standing <= 9) return "Unknown";
                    if (standing <= 24) return "Preferred Patron";
                    if (standing <= 49) return "Guild Factor";
                    if (standing <= 79) return "Trade Magnate's Ally";
                    return "Golden Ledger";

                case ModernFactionGroup.Nobility:
                    if (standing <= -10) return "Marked Dissident";
                    if (standing <= 9) return "Unknown";
                    if (standing <= 24) return "Recognized Blade";
                    if (standing <= 49) return "Court Retainer";
                    if (standing <= 79) return "Regional Champion";
                    return "Legend of the Realm";

                case ModernFactionGroup.Scholars:
                    if (standing <= -10) return "Distrusted";
                    if (standing <= 9) return "Unknown";
                    if (standing <= 24) return "Trusted Seeker";
                    if (standing <= 49) return "Temple Ward";
                    if (standing <= 79) return "Sanctified Ally";
                    return "Keeper of the Veil";

                case ModernFactionGroup.Underworld:
                    if (standing <= -10) return "Marked Snitch";
                    if (standing <= 9) return "Outsider";
                    if (standing <= 24) return "Shadow Contact";
                    if (standing <= 49) return "Known Fixer";
                    if (standing <= 79) return "Syndicate Enforcer";
                    return "Kingpin's Equal";

                default:
                    return "Unknown";
            }
        }

        public static string GetActivePerkSummary(ModernFactionGroup group, int standing, int regionIndex = -1)
        {
            switch (group)
            {
                case ModernFactionGroup.Commonfolk:
                    if (standing <= -10) return "+25% inn room cost";
                    if (standing >= 50) return "Free inn rooms";
                    if (standing >= 25) return "50% off inn rooms";
                    if (standing >= 10) return "25% off inn rooms";
                    return "Baseline";

                case ModernFactionGroup.Merchants:
                    if (standing <= -10) return "10% worse shop prices";
                    if (standing >= 80) return "20% better shop prices";
                    if (standing >= 50) return "15% better shop prices";
                    if (standing >= 25) return "10% better shop prices";
                    if (standing >= 10) return "5% better shop prices";
                    return "Baseline";

                case ModernFactionGroup.Nobility:
                {
                    int renown = GetRegionalRenownScore(regionIndex);
                    int gate = Mathf.Max(standing, renown);
                    if (standing <= -10) return "Court distrust";
                    if (gate >= 80) return "Apex bounties unlocked";
                    if (gate >= 25) return "High-Stakes bounties unlocked";
                    if (standing >= 10) return "Court recognition";
                    return "Baseline";
                }

                case ModernFactionGroup.Scholars:
                    if (standing <= -10) return "+25% temple cure cost";
                    if (standing >= 80) return "Free temple cures & healing; better relic finds";
                    if (standing >= 50) return "Free temple cures & healing";
                    if (standing >= 25) return "50% off disease cures";
                    if (standing >= 10) return "25% off disease cures";
                    return "Baseline";

                case ModernFactionGroup.Underworld:
                    if (standing <= -10) return "No quiet cuts";
                    if (standing >= 80) return "Shady contract turn-ins (+75% gold)";
                    if (standing >= 50) return "Shady contract turn-ins (+50% gold)";
                    if (standing >= 25) return "Shady contract turn-ins (+35% gold)";
                    if (standing >= 10) return "Shady contract turn-ins (+20% gold)";
                    return "Baseline";

                default:
                    return "Baseline";
            }
        }

        /// <summary>Merchant buy/sell multiplier delta from baseline 1.0. Positive = more expensive to buy / better to sell.</summary>
        public static float GetMerchantBuyMult()
        {
            int s = GetEffectiveStanding(ModernFactionGroup.Merchants);
            if (s <= -10) return 1.10f;
            if (s >= 80) return 0.80f;
            if (s >= 50) return 0.85f;
            if (s >= 25) return 0.90f;
            if (s >= 10) return 0.95f;
            return 1f;
        }

        public static float GetMerchantSellMult()
        {
            int s = GetEffectiveStanding(ModernFactionGroup.Merchants);
            if (s <= -10) return 0.90f;
            if (s >= 80) return 1.20f;
            if (s >= 50) return 1.15f;
            if (s >= 25) return 1.10f;
            if (s >= 10) return 1.05f;
            return 1f;
        }

        public static float GetInnRoomCostMult(out bool freeRooms)
        {
            freeRooms = false;
            int s = GetEffectiveStanding(ModernFactionGroup.Commonfolk);
            if (s <= -10) return 1.25f;
            if (s >= 50)
            {
                freeRooms = true;
                return 0f;
            }
            if (s >= 25) return 0.50f;
            if (s >= 10) return 0.75f;
            return 1f;
        }

        public static float GetTempleCureCostMult(out bool freeCures)
        {
            freeCures = false;
            int s = GetEffectiveStanding(ModernFactionGroup.Scholars);
            if (s <= -10) return 1.25f;
            if (s >= 50)
            {
                freeCures = true;
                return 0f;
            }
            if (s >= 25) return 0.50f;
            if (s >= 10) return 0.75f;
            return 1f;
        }

        public static bool HasFreeTempleHealing()
        {
            return GetEffectiveStanding(ModernFactionGroup.Scholars) >= 50;
        }

        public static bool HasBoostedRelicDropChance()
        {
            return GetEffectiveStanding(ModernFactionGroup.Scholars) >= 80;
        }

        /// <summary>Standing-tier gold payout bonus for standard contract turn-in (0..0.75).</summary>
        public static float GetContractPayoutBonus(int sponsorStanding, int nobilityStanding)
        {
            int tier = Mathf.Max(sponsorStanding, nobilityStanding);
            if (tier >= 80) return 0.75f;
            if (tier >= 50) return 0.50f;
            if (tier >= 25) return 0.30f;
            if (tier >= 10) return 0.15f;
            return 0f;
        }

        /// <summary>Underworld shady turn-in gold bonus (0..0.75).</summary>
        public static float GetShadyPayoutBonus(int underworldStanding)
        {
            if (underworldStanding >= 80) return 0.75f;
            if (underworldStanding >= 50) return 0.50f;
            if (underworldStanding >= 25) return 0.35f;
            if (underworldStanding >= 10) return 0.20f;
            return 0f;
        }

        public static bool IsMorallyGrayContract(string title)
        {
            if (string.IsNullOrEmpty(title))
                return false;
            return title.IndexOf("Quiet Political Favor", StringComparison.OrdinalIgnoreCase) >= 0
                || title.IndexOf("Bleeding Ledger", StringComparison.OrdinalIgnoreCase) >= 0
                || title.IndexOf("Forged Guild Seal", StringComparison.OrdinalIgnoreCase) >= 0
                || title.IndexOf("Two-Faced Magistrate", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool CanOfferShadyTurnIn(ModernContractState contract)
        {
            if (contract == null)
                return false;
            if (GetEffectiveStanding(ModernFactionGroup.Underworld) >= 10)
                return true;
            return IsMorallyGrayContract(contract.Title);
        }

        /// <summary>Half-delta for bay-wide ripple / SGroup mirror; minimum ±1 when delta != 0.</summary>
        public static int HalfDeltaMinOne(int delta)
        {
            if (delta == 0)
                return 0;
            int half = Mathf.RoundToInt(delta * 0.5f);
            if (half == 0)
                half = delta > 0 ? 1 : -1;
            return half;
        }

        /// <summary>
        /// Apply authored (or fallback) faction deltas to the current region, optional bay-wide
        /// ripple + SGroupReputations, LegalRep civic balance, and Knightly Order sync.
        /// Returns non-zero change lines for completion summaries.
        /// </summary>
        public static List<string> Apply(FactionRepProfile profile, out bool appliedBayWide)
        {
            appliedBayWide = false;
            var lines = new List<string>();
            if (!profile.IsSet || !profile.HasAnyDelta)
                return lines;

            int regionIndex = GetCurrentRegionIndex();
            RegionFactionEntry local = GetOrCreateRegionEntry(regionIndex);
            RegionFactionEntry bay = GetBayWideEntry();

            int nobilityDelta = profile.Nobility;
            int commonfolkDelta = profile.Commonfolk;
            int underworldDelta = profile.Underworld;

            ApplyGroup(local, bay, ModernFactionGroup.Commonfolk, profile.Commonfolk, profile.IsBayWide, lines);
            ApplyGroup(local, bay, ModernFactionGroup.Merchants, profile.Merchants, profile.IsBayWide, lines);
            ApplyGroup(local, bay, ModernFactionGroup.Nobility, profile.Nobility, profile.IsBayWide, lines);
            ApplyGroup(local, bay, ModernFactionGroup.Scholars, profile.Scholars, profile.IsBayWide, lines);
            ApplyGroup(local, bay, ModernFactionGroup.Underworld, profile.Underworld, profile.IsBayWide, lines);

            if (profile.IsBayWide && profile.HasAnyDelta)
                appliedBayWide = true;

            // LegalRep from Nobility + Commonfolk civic balance, penalized by Underworld gains.
            int legalDelta = Mathf.RoundToInt(nobilityDelta * 0.6f + commonfolkDelta * 0.4f);
            if (underworldDelta > 0)
                legalDelta -= Mathf.Max(0, underworldDelta / 2);
            ApplyLegalRep(regionIndex, legalDelta);

            // Knightly Order mirrors Nobility delta.
            if (nobilityDelta != 0)
                ApplyKnightlyOrder(nobilityDelta);

            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.Save();

            return lines;
        }

        static void ApplyGroup(
            RegionFactionEntry local,
            RegionFactionEntry bay,
            ModernFactionGroup group,
            int delta,
            bool bayWide,
            List<string> lines)
        {
            if (delta == 0)
                return;

            local.Add(group, delta);

            string line = "- " + GroupDisplayName(group) + ": " + FormatDelta(delta);
            if (bayWide)
            {
                int half = HalfDeltaMinOne(delta);
                bay.Add(group, half);
                MirrorSGroupReputation(group, half);
                line += " (Bay-wide ripple)";
            }
            lines.Add(line);
        }

        static void MirrorSGroupReputation(ModernFactionGroup group, int delta)
        {
            if (delta == 0)
                return;
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                    return;
                short[] reps = GameManager.Instance.PlayerEntity.SGroupReputations;
                if (reps == null)
                    return;
                int idx = (int)ToSocialGroup(group);
                if (idx < 0 || idx >= reps.Length)
                    return;
                int next = ClampStanding(reps[idx] + delta);
                reps[idx] = (short)next;
            }
            catch { /* sgroup unavailable */ }
        }

        static void ApplyLegalRep(int regionIndex, int delta)
        {
            if (delta == 0)
                return;
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                    return;
                PlayerEntity pe = GameManager.Instance.PlayerEntity;
                if (pe.RegionData == null || regionIndex < 0 || regionIndex >= pe.RegionData.Length)
                    return;
                int next = ClampStanding(pe.RegionData[regionIndex].LegalRep + delta);
                pe.RegionData[regionIndex].LegalRep = (short)next;
            }
            catch { /* region data unavailable */ }
        }

        static void ApplyKnightlyOrder(int delta)
        {
            if (delta == 0)
                return;
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                    return;
                GameManager.Instance.PlayerEntity.FactionData.ChangeReputation(
                    (int)FactionFile.FactionIDs.Generic_Knightly_Order, delta, false);
            }
            catch { /* faction table may omit id */ }
        }

        public static string FormatDelta(int delta)
        {
            if (delta > 0)
                return "+" + delta;
            return delta.ToString();
        }

        /// <summary>Apply a single-group standing change (contracts, shady cuts).</summary>
        public static void ApplySingleGroup(ModernFactionGroup group, int delta, bool bayWide = false)
        {
            if (delta == 0)
                return;
            var profile = new FactionRepProfile { IsSet = true, IsBayWide = bayWide };
            switch (group)
            {
                case ModernFactionGroup.Commonfolk: profile.Commonfolk = delta; break;
                case ModernFactionGroup.Merchants: profile.Merchants = delta; break;
                case ModernFactionGroup.Scholars: profile.Scholars = delta; break;
                case ModernFactionGroup.Nobility: profile.Nobility = delta; break;
                case ModernFactionGroup.Underworld: profile.Underworld = delta; break;
            }
            bool unused;
            Apply(profile, out unused);
        }

        public static ModernFactionGroup ResolveSponsorGroup(string title)
        {
            if (string.IsNullOrEmpty(title))
                return ModernFactionGroup.Commonfolk;

            // Merchants
            if (ContainsAny(title, "Stolen Plate", "Bleeding Ledger", "Missing Caravan", "Moonlit Highwaymen"))
                return ModernFactionGroup.Merchants;
            // Nobility
            if (ContainsAny(title, "Quiet Political Favor", "Two-Faced Magistrate", "Forged Guild Seal"))
                return ModernFactionGroup.Nobility;
            // Scholars
            if (ContainsAny(title, "Bookseller's Lost Hours", "Storm-Selling Mage", "Whispering Idol"))
                return ModernFactionGroup.Scholars;
            // Commonfolk (default for beast / poison / claws / scuttlers / pit)
            return ModernFactionGroup.Commonfolk;
        }

        static bool ContainsAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (!string.IsNullOrEmpty(needles[i])
                    && haystack.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>Exact reactive recognition lines for hub NPCs by social group standing.</summary>
        public static bool TryGetRecognitionLine(FactionFile.SocialGroups social, out string line)
        {
            line = null;
            ModernFactionGroup group = FromSocialGroup(social);
            int standing = GetEffectiveStanding(group);

            switch (group)
            {
                case ModernFactionGroup.Commonfolk:
                    if (standing >= 50)
                    {
                        line = "Everyone on this street knows your name. You've bled for ordinary folk here—your room's on the house.";
                        return true;
                    }
                    if (standing >= 25)
                    {
                        line = "Word gets around fast in the taverns. Folks sleep easier knowing you're in town.";
                        return true;
                    }
                    if (standing <= -10)
                    {
                        line = "People talk, you know. Keep your business short and your hands where I can see them.";
                        return true;
                    }
                    break;

                case ModernFactionGroup.Merchants:
                    if (standing >= 50)
                    {
                        line = "Ah, good to see you! Any friend of the trade houses gets my sharpest prices—take a look.";
                        return true;
                    }
                    if (standing >= 25)
                    {
                        line = "The caravans and guild ledgers speak well of you. I can shave a little off the sticker price.";
                        return true;
                    }
                    if (standing <= -10)
                    {
                        line = "You've cost good merchants coin. Don't expect any favors at my counter.";
                        return true;
                    }
                    break;

                case ModernFactionGroup.Nobility:
                    if (standing >= 50)
                    {
                        line = "Your deeds have reached the court. The realm remembers those who keep order in the Bay.";
                        return true;
                    }
                    if (standing >= 25)
                    {
                        line = "The magistrates know your record. Keep proving your worth and bigger warrants will come your way.";
                        return true;
                    }
                    if (standing <= -10)
                    {
                        line = "The court has a long memory for troublemakers. Watch your step in this province.";
                        return true;
                    }
                    break;

                case ModernFactionGroup.Scholars:
                    if (standing >= 50)
                    {
                        line = "The sanctuaries speak of you with gratitude. Our cures and blessings are yours without coin.";
                        return true;
                    }
                    if (standing >= 25)
                    {
                        line = "You've shown rare restraint with things best left sealed. The temple will not forget it.";
                        return true;
                    }
                    if (standing <= -10)
                    {
                        line = "Reckless hands bring curses down on us all. Do not expect charity from these halls.";
                        return true;
                    }
                    break;

                case ModernFactionGroup.Underworld:
                    if (standing >= 50)
                    {
                        line = "Half the alleys in this province whisper your name. Name your price—we've got work that pays real coin.";
                        return true;
                    }
                    if (standing >= 25)
                    {
                        line = "Word is you know how to keep a mouth shut and settle a ledger quietly. That's worth gold around here.";
                        return true;
                    }
                    if (standing <= -10)
                    {
                        line = "You've got a habit of handing secrets to magistrates. Don't expect any quiet cuts from us.";
                        return true;
                    }
                    break;
            }

            return false;
        }
    }
}
